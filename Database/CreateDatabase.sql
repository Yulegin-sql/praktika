-- Учебная база для системы заказа выставочной печатной продукции.
-- Повторный запуск сохраняет внесённые заказы и остатки.
USE master;
GO
IF DB_ID(N'KultmostPractice') IS NULL
    EXEC(N'CREATE DATABASE [KultmostPractice]');
GO
USE KultmostPractice;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Roles (
        RoleID int IDENTITY PRIMARY KEY,
        RoleName nvarchar(30) NOT NULL UNIQUE
    );
    CREATE TABLE dbo.Users (
        UserID int IDENTITY PRIMARY KEY,
        Login nvarchar(50) NOT NULL UNIQUE CHECK (LEN(LTRIM(RTRIM(Login))) > 0),
        LastName nvarchar(50) NOT NULL,
        FirstName nvarchar(50) NOT NULL,
        Patronymic nvarchar(50) NULL,
        RoleID int NOT NULL REFERENCES dbo.Roles(RoleID)
    );
    CREATE TABLE dbo.Clients (
        ClientID int IDENTITY PRIMARY KEY,
        LastName nvarchar(50) NOT NULL CHECK (LEN(LTRIM(RTRIM(LastName))) > 0),
        FirstName nvarchar(50) NOT NULL CHECK (LEN(LTRIM(RTRIM(FirstName))) > 0),
        Patronymic nvarchar(50) NULL
    );
    CREATE TABLE dbo.Categories (
        CategoryID int IDENTITY PRIMARY KEY,
        CategoryName nvarchar(100) NOT NULL UNIQUE
    );
    CREATE TABLE dbo.Subcategories (
        SubcategoryID int IDENTITY PRIMARY KEY,
        CategoryID int NOT NULL REFERENCES dbo.Categories(CategoryID),
        SubcategoryName nvarchar(100) NOT NULL,
        UNIQUE (CategoryID, SubcategoryName)
    );
    CREATE TABLE dbo.Manufacturers (
        ManufacturerID int IDENTITY PRIMARY KEY,
        ManufacturerName nvarchar(150) NOT NULL UNIQUE
    );
    CREATE TABLE dbo.Products (
        ProductID int IDENTITY PRIMARY KEY,
        ProductName nvarchar(150) NOT NULL,
        ManufacturerID int NOT NULL REFERENCES dbo.Manufacturers(ManufacturerID),
        SubcategoryID int NOT NULL REFERENCES dbo.Subcategories(SubcategoryID),
        Material nvarchar(200) NOT NULL,
        Description nvarchar(1000) NULL,
        Price decimal(10,2) NOT NULL CHECK (Price > 0),
        ImagePath nvarchar(260) NULL
    );
    CREATE TABLE dbo.Formats (
        FormatID int IDENTITY PRIMARY KEY,
        FormatName nvarchar(30) NOT NULL UNIQUE
    );
    CREATE TABLE dbo.ProductVariants (
        VariantID int IDENTITY PRIMARY KEY,
        ProductID int NOT NULL REFERENCES dbo.Products(ProductID),
        FormatID int NOT NULL REFERENCES dbo.Formats(FormatID),
        Stock int NOT NULL CHECK (Stock >= 0),
        UNIQUE (ProductID, FormatID)
    );
    CREATE TABLE dbo.Orders (
        OrderID int IDENTITY PRIMARY KEY,
        OrderDate datetime2(0) NOT NULL,
        ClientID int NOT NULL REFERENCES dbo.Clients(ClientID),
        CreatedByID int NOT NULL REFERENCES dbo.Users(UserID)
    );
    CREATE TABLE dbo.OrderItems (
        OrderID int NOT NULL REFERENCES dbo.Orders(OrderID),
        VariantID int NOT NULL REFERENCES dbo.ProductVariants(VariantID),
        Quantity int NOT NULL CHECK (Quantity > 0),
        UnitPrice decimal(10,2) NOT NULL CHECK (UnitPrice >= 0),
        PRIMARY KEY (OrderID, VariantID)
    );
    CREATE INDEX IX_Orders_Date ON dbo.Orders(OrderDate, OrderID);
    CREATE INDEX IX_OrderItems_Variant ON dbo.OrderItems(VariantID);
    INSERT dbo.Roles(RoleName) VALUES (N'Клиент'),(N'Менеджер'),(N'Администратор');
    INSERT dbo.Users(Login, LastName, FirstName, RoleID)
        SELECT v.Login, N'Учебный', v.FirstName, r.RoleID
        FROM (VALUES (N'demo1',N'Клиент',N'Клиент'),(N'demo2',N'Менеджер',N'Менеджер'),(N'demo3',N'Администратор',N'Администратор')) v(Login,FirstName,RoleName)
        JOIN dbo.Roles r ON r.RoleName=v.RoleName;
    INSERT dbo.Clients(LastName,FirstName) VALUES (N'Примерова',N'Анна'),(N'Примеров',N'Иван'),(N'Примерова',N'Ольга');
    INSERT dbo.Categories(CategoryName) VALUES (N'Репродукции'),(N'Постеры'),(N'Каталоги');
    INSERT dbo.Subcategories(CategoryID, SubcategoryName) VALUES
        (1,N'Пейзажи'),(1,N'Натюрморты'),(2,N'Графика'),(2,N'Фотография'),(3,N'Выставки'),(3,N'Коллекции');
    INSERT dbo.Manufacturers(ManufacturerName) VALUES
        (N'Учебная типография 1'),(N'Учебная типография 2'),(N'Учебная типография 3');
    INSERT dbo.Formats(FormatName) VALUES (N'А4'),(N'А3'),(N'А5'),(N'А6');
    DECLARE @n int=1, @product int;
    WHILE @n <= 36
    BEGIN
        INSERT dbo.Products(ProductName,ManufacturerID,SubcategoryID,Material,Description,Price,ImagePath)
        VALUES (CASE @n WHEN 1 THEN N'Репродукция «Тихий берег»'
                       WHEN 2 THEN N'Репродукция «Утро над рекой»'
                       ELSE CONCAT(CASE WHEN @n<=12 THEN N'Репродукция' WHEN @n<=24 THEN N'Постер' ELSE N'Каталог' END,
                                   N' № ',@n) END,
                (@n-1)%3+1, (@n-1)/6+1, N'Бумага', N'Демонстрационная карточка выставочной продукции.',
                350+(@n-1)*50, CASE @n WHEN 1 THEN N'Images/quiet-bank.png' WHEN 2 THEN N'Images/river-morning.png' END);
        SET @product=CONVERT(int,SCOPE_IDENTITY());
        INSERT dbo.ProductVariants(ProductID,FormatID,Stock) VALUES
            (@product,CASE WHEN @n<=24 THEN 1 ELSE 3 END,CASE @n WHEN 1 THEN 12 ELSE 7 END),
            (@product,CASE WHEN @n<=24 THEN 2 ELSE 4 END,CASE @n WHEN 1 THEN 4 WHEN 2 THEN 0 ELSE 3 END);
        SET @n+=1;
    END;
    -- Три демонстрационных заказа вне контрольного примера «Тихий берег».
    DECLARE @o1 int, @o2 int, @o3 int;
    INSERT dbo.Orders(OrderDate, ClientID, CreatedByID) VALUES (SYSDATETIME(),1,2);
    SET @o1=CONVERT(int,SCOPE_IDENTITY());
    INSERT dbo.Orders(OrderDate, ClientID, CreatedByID) VALUES (SYSDATETIME(),2,2);
    SET @o2=CONVERT(int,SCOPE_IDENTITY());
    INSERT dbo.Orders(OrderDate, ClientID, CreatedByID) VALUES (SYSDATETIME(),3,3);
    SET @o3=CONVERT(int,SCOPE_IDENTITY());
    INSERT dbo.OrderItems(OrderID,VariantID,Quantity,UnitPrice)
        SELECT s.OrderID,s.VariantID,s.Quantity,p.Price
        FROM (VALUES (@o1,5,2),(@o1,6,1),(@o2,7,1),(@o2,9,1),(@o3,11,1)) s(OrderID,VariantID,Quantity)
        JOIN dbo.ProductVariants v ON v.VariantID=s.VariantID
        JOIN dbo.Products p ON p.ProductID=v.ProductID;
    UPDATE v SET Stock=v.Stock-x.Quantity
        FROM dbo.ProductVariants v
        JOIN (SELECT VariantID,SUM(Quantity) AS Quantity FROM dbo.OrderItems GROUP BY VariantID) x
        ON v.VariantID=x.VariantID;
END;
COMMIT;
GO
IF TYPE_ID(N'dbo.OrderLineInput') IS NULL
    EXEC(N'CREATE TYPE dbo.OrderLineInput AS TABLE (VariantID int NOT NULL PRIMARY KEY, Quantity int NOT NULL CHECK (Quantity>0), ExpectedPrice decimal(10,2) NOT NULL CHECK (ExpectedPrice>0));');
GO
CREATE OR ALTER PROCEDURE dbo.SaveOrder
    @UserID int, @ClientID int, @Items dbo.OrderLineInput READONLY, @OrderID int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserID=@UserID)
        THROW 50001, N'Войдите в приложение перед оформлением заказа.', 1;
    IF NOT EXISTS (SELECT 1 FROM @Items)
        THROW 50002, N'Добавьте хотя бы одну позицию.', 1;
    BEGIN TRY
        BEGIN TRANSACTION;
        UPDATE v SET Stock=v.Stock-i.Quantity
            FROM dbo.ProductVariants v JOIN @Items i ON i.VariantID=v.VariantID
            WHERE v.Stock>=i.Quantity;
        DECLARE @updated int=@@ROWCOUNT;
        IF @updated <> (SELECT COUNT(*) FROM @Items)
            THROW 50003, N'Изменились остатки. Обновите каталог и проверьте количество.', 1;
        IF EXISTS (SELECT 1 FROM @Items i JOIN dbo.ProductVariants v ON v.VariantID=i.VariantID
                   JOIN dbo.Products p WITH (HOLDLOCK) ON p.ProductID=v.ProductID
                   WHERE p.Price<>i.ExpectedPrice)
            THROW 50010, N'Цена изменилась. Обновите каталог и заново выберите позицию.', 1;
        INSERT dbo.Orders(OrderDate,ClientID,CreatedByID) VALUES (SYSDATETIME(),@ClientID,@UserID);
        SET @OrderID=CONVERT(int,SCOPE_IDENTITY());
        INSERT dbo.OrderItems(OrderID,VariantID,Quantity,UnitPrice)
            SELECT @OrderID,VariantID,Quantity,ExpectedPrice FROM @Items;
        COMMIT;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK;
        THROW;
    END CATCH
END;
GO
CREATE OR ALTER PROCEDURE dbo.RemoveOrder
    @UserID int, @OrderID int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleID=u.RoleID
                   WHERE u.UserID=@UserID AND r.RoleName IN (N'Менеджер',N'Администратор'))
        THROW 50004, N'Удаление заказа доступно менеджеру и администратору.', 1;
    BEGIN TRY
        BEGIN TRANSACTION;
        IF NOT EXISTS (SELECT 1 FROM dbo.Orders WITH (UPDLOCK,HOLDLOCK) WHERE OrderID=@OrderID)
            THROW 50005, N'Заказ уже удалён. Обновите список.', 1;
        UPDATE v SET Stock=v.Stock+i.Quantity
            FROM dbo.ProductVariants v JOIN dbo.OrderItems i ON i.VariantID=v.VariantID
            WHERE i.OrderID=@OrderID;
        DELETE dbo.OrderItems WHERE OrderID=@OrderID;
        DELETE dbo.Orders WHERE OrderID=@OrderID;
        COMMIT;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK;
        THROW;
    END CATCH
END;
GO
CREATE OR ALTER PROCEDURE dbo.RemoveOrderItem
    @UserID int, @OrderID int, @VariantID int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleID=u.RoleID
                   WHERE u.UserID=@UserID AND r.RoleName=N'Администратор')
        THROW 50006, N'Изменение состава доступно администратору.', 1;
    BEGIN TRY
        BEGIN TRANSACTION;
        IF NOT EXISTS (SELECT 1 FROM dbo.Orders WITH (UPDLOCK,HOLDLOCK) WHERE OrderID=@OrderID)
            THROW 50005, N'Заказ уже удалён. Обновите список.', 1;
        IF (SELECT COUNT(*) FROM dbo.OrderItems WHERE OrderID=@OrderID)<=1
            THROW 50007, N'Последнюю строку можно удалить только вместе с заказом.', 1;
        UPDATE v SET Stock=v.Stock+i.Quantity
            FROM dbo.ProductVariants v JOIN dbo.OrderItems i ON i.VariantID=v.VariantID
            WHERE i.OrderID=@OrderID AND i.VariantID=@VariantID;
        IF @@ROWCOUNT<>1
            THROW 50008, N'Позиция уже удалена. Обновите список.', 1;
        DELETE dbo.OrderItems WHERE OrderID=@OrderID AND VariantID=@VariantID;
        COMMIT;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK;
        THROW;
    END CATCH
END;
GO
CREATE OR ALTER PROCEDURE dbo.ChangeOrderDate
    @UserID int, @OrderID int, @OrderDate datetime2(0)
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleID=u.RoleID
                   WHERE u.UserID=@UserID AND r.RoleName=N'Администратор')
        THROW 50009, N'Изменение даты доступно администратору.', 1;
    UPDATE dbo.Orders SET OrderDate=@OrderDate WHERE OrderID=@OrderID;
    IF @@ROWCOUNT<>1
        THROW 50005, N'Заказ уже удалён. Обновите список.', 1;
END;
GO
