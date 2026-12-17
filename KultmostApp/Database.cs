using System;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Text.RegularExpressions;

namespace KultmostApp
{
    internal sealed class Session
    {
        public int UserId { get; }
        public string Name { get; }
        public string Role { get; }
        public bool CanManageOrders => Role == "Менеджер" || IsAdmin;
        public bool IsAdmin => Role == "Администратор";

        public Session(int userId, string name, string role)
        {
            UserId = userId;
            Name = name;
            Role = role;
        }
    }

    internal sealed class Database
    {
        private readonly string connectionString;
        private bool localDatabaseChecked;

        public Database(string connectionString)
        {
            this.connectionString = connectionString;
        }

        public void PrepareLocalDatabase()
        {
            if (localDatabaseChecked) return;

            var settings = new SqlConnectionStringBuilder(connectionString);
            if (!settings.IntegratedSecurity ||
                !settings.DataSource.StartsWith(@"(localdb)\", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(settings.InitialCatalog, "KultmostPractice", StringComparison.OrdinalIgnoreCase) ||
                !string.IsNullOrEmpty(settings.AttachDBFilename))
            {
                localDatabaseChecked = true;
                return;
            }

            settings.InitialCatalog = "master";
            settings.Pooling = false;
            using (var connection = new SqlConnection(settings.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(@"
                    DECLARE @result int;
                    EXEC @result=sys.sp_getapplock @Resource=N'KultmostPractice:setup',
                        @LockMode=N'Exclusive', @LockOwner=N'Session', @LockTimeout=15000;
                    IF @result<0 THROW 50011,N'База ещё готовится. Нажмите «Обновить» через несколько секунд.',1;
                    SELECT DB_ID(N'KultmostPractice');", connection))
                {
                    if (command.ExecuteScalar() == DBNull.Value)
                    {
                        using (var stream = typeof(Database).Assembly.GetManifestResourceStream("Kultmost.CreateDatabase.sql"))
                        {
                            if (stream == null)
                                throw new InvalidOperationException("Не найден встроенный скрипт создания базы. Пересоберите решение.");
                            using (var reader = new StreamReader(stream))
                            {
                                string script = reader.ReadToEnd();
                                foreach (var batch in Regex.Split(script, @"(?im)^[ \t]*GO[ \t]*\r?$"))
                                {
                                    if (string.IsNullOrWhiteSpace(batch)) continue;
                                    command.CommandText = batch;
                                    command.CommandTimeout = 90;
                                    command.ExecuteNonQuery();
                                }
                            }
                        }
                    }
                }
                // A non-pooled session releases its setup lock when disposed.
            }

            localDatabaseChecked = true;
        }

        private SqlConnection Connect()
        {
            var connection = new SqlConnection(connectionString);
            try
            {
                connection.Open();
                return connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }

        private DataTable Query(string sql, params SqlParameter[] parameters)
        {
            using (var connection = Connect())
            using (var command = new SqlCommand(sql, connection))
            using (var adapter = new SqlDataAdapter(command))
            {
                command.Parameters.AddRange(parameters);
                var table = new DataTable();
                adapter.Fill(table);
                return table;
            }
        }

        private static SqlParameter Int(string name, int value) =>
            new SqlParameter(name, SqlDbType.Int) { Value = value };

        public Session Login(string login)
        {
            var table = Query(@"SELECT u.UserID, CONCAT(u.LastName, N' ', u.FirstName) AS DisplayName, r.RoleName
                FROM dbo.Users u JOIN dbo.Roles r ON r.RoleID=u.RoleID WHERE u.Login=@login",
                new SqlParameter("@login", SqlDbType.NVarChar, 50) { Value = login });
            if (table.Rows.Count == 0)
                return null;
            var row = table.Rows[0];
            return new Session(row.Field<int>("UserID"), row.Field<string>("DisplayName"), row.Field<string>("RoleName"));
        }

        public DataTable Categories() =>
            Query("SELECT CategoryID, CategoryName FROM dbo.Categories ORDER BY CategoryName");

        public DataTable Subcategories(int categoryId) =>
            Query(@"SELECT SubcategoryID, SubcategoryName FROM dbo.Subcategories
                    WHERE @category=0 OR CategoryID=@category ORDER BY SubcategoryName",
                    Int("@category", categoryId));

        public DataTable Catalog(string search, int categoryId, int subcategoryId, int sort)
        {
            string order = sort == 1 ? "p.Price ASC, p.ProductName" :
                           sort == 2 ? "p.Price DESC, p.ProductName" : "p.ProductName";
            return Query(@"SELECT v.VariantID,p.ProductName,f.FormatName,c.CategoryName,s.SubcategoryName,
                        m.ManufacturerName,p.Material,p.Description,p.ImagePath,p.Price,v.Stock
                    FROM dbo.ProductVariants v
                    JOIN dbo.Products p ON p.ProductID=v.ProductID
                    JOIN dbo.Formats f ON f.FormatID=v.FormatID
                    JOIN dbo.Subcategories s ON s.SubcategoryID=p.SubcategoryID
                    JOIN dbo.Categories c ON c.CategoryID=s.CategoryID
                    JOIN dbo.Manufacturers m ON m.ManufacturerID=p.ManufacturerID
                    WHERE (@search=N'' OR CHARINDEX(@search,p.ProductName)>0)
                      AND (@category=0 OR c.CategoryID=@category)
                      AND (@subcategory=0 OR s.SubcategoryID=@subcategory)
                    ORDER BY " + order + ", v.VariantID",
                    new SqlParameter("@search", SqlDbType.NVarChar, 150) { Value = search },
                    Int("@category", categoryId), Int("@subcategory", subcategoryId));
        }

        public DataTable Clients() =>
            Query(@"SELECT ClientID, CONCAT(LastName,N' ',FirstName,COALESCE(N' '+Patronymic,N'')) AS FullName
                    FROM dbo.Clients ORDER BY LastName, FirstName, ClientID");

        public int AddClient(string lastName, string firstName, string patronymic)
        {
            var row = Query(@"INSERT dbo.Clients(LastName,FirstName,Patronymic)
                    OUTPUT INSERTED.ClientID VALUES (@lastName,@firstName,@patronymic)",
                new SqlParameter("@lastName", SqlDbType.NVarChar, 50) { Value = lastName },
                new SqlParameter("@firstName", SqlDbType.NVarChar, 50) { Value = firstName },
                new SqlParameter("@patronymic", SqlDbType.NVarChar, 50) { Value = string.IsNullOrEmpty(patronymic) ? (object)DBNull.Value : patronymic });
            return row.Rows[0].Field<int>("ClientID");
        }

        public int SaveOrder(Session session, int clientId, DataTable lines)
        {
            using (var connection = Connect())
            using (var command = new SqlCommand("dbo.SaveOrder", connection))
            {
                command.CommandType = CommandType.StoredProcedure;
                command.Parameters.Add(Int("@UserID", session.UserId));
                command.Parameters.Add(Int("@ClientID", clientId));
                command.Parameters.Add("@Items", SqlDbType.Structured).Value = lines;
                command.Parameters["@Items"].TypeName = "dbo.OrderLineInput";
                var output = command.Parameters.Add("@OrderID", SqlDbType.Int);
                output.Direction = ParameterDirection.Output;
                command.ExecuteNonQuery();
                return (int)output.Value;
            }
        }

        public DataTable Orders(DateTime after, DateTime before) =>
            Query(@"SELECT o.OrderID,o.OrderDate,CONCAT(c.LastName,N' ',c.FirstName,COALESCE(N' '+c.Patronymic,N'')) AS FullName,
                           COALESCE((SELECT SUM(i.UnitPrice*i.Quantity) FROM dbo.OrderItems i WHERE i.OrderID=o.OrderID),0) AS Total
                    FROM dbo.Orders o JOIN dbo.Clients c ON c.ClientID=o.ClientID
                    WHERE o.OrderDate>=@after AND o.OrderDate<@before
                    ORDER BY o.OrderDate DESC,o.OrderID DESC",
                    new SqlParameter("@after", SqlDbType.DateTime2) { Value = after },
                    new SqlParameter("@before", SqlDbType.DateTime2) { Value = before });

        public DataTable Items(int orderId) =>
            Query(@"SELECT i.VariantID,p.ProductName,f.FormatName,i.Quantity,i.UnitPrice,
                           i.Quantity*i.UnitPrice AS LineTotal
                    FROM dbo.OrderItems i JOIN dbo.ProductVariants v ON v.VariantID=i.VariantID
                    JOIN dbo.Products p ON p.ProductID=v.ProductID
                    JOIN dbo.Formats f ON f.FormatID=v.FormatID
                    WHERE i.OrderID=@order ORDER BY p.ProductName,f.FormatName,i.VariantID", Int("@order", orderId));

        private void Execute(string procedure, params SqlParameter[] parameters)
        {
            using (var connection = Connect())
            using (var command = new SqlCommand(procedure, connection))
            {
                command.CommandType = CommandType.StoredProcedure;
                command.Parameters.AddRange(parameters);
                command.ExecuteNonQuery();
            }
        }

        public void RemoveOrder(Session session, int orderId) =>
            Execute("dbo.RemoveOrder", Int("@UserID", session.UserId), Int("@OrderID", orderId));

        public void RemoveItem(Session session, int orderId, int variantId) =>
            Execute("dbo.RemoveOrderItem", Int("@UserID", session.UserId), Int("@OrderID", orderId), Int("@VariantID", variantId));

        public void ChangeDate(Session session, int orderId, DateTime date) =>
            Execute("dbo.ChangeOrderDate", Int("@UserID", session.UserId), Int("@OrderID", orderId),
                new SqlParameter("@OrderDate", SqlDbType.DateTime2) { Value = date });
    }
}
