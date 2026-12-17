using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace KultmostApp
{
    internal static class Ui
    {
        public static readonly Color Ink = Color.FromArgb(35, 42, 54);
        public static readonly Color Accent = Color.FromArgb(43, 81, 105);
        public static readonly Color Paper = Color.FromArgb(247, 248, 250);

        public static Button Button(string title, EventHandler click)
        {
            var button = new Button
            {
                Text = title, AutoSize = true, Height = 32, Padding = new Padding(6, 0, 6, 0),
                BackColor = Color.White, ForeColor = Ink, UseVisualStyleBackColor = false
            };
            button.Click += click;
            return button;
        }

        public static Label Label(string text, bool heading = false)
        {
            var label = new Label { Text = text, AutoSize = true, ForeColor = Ink, Margin = new Padding(3, 7, 6, 4) };
            if (heading) label.Font = new Font("Segoe UI", 17, FontStyle.Bold);
            return label;
        }

        public static FlowLayoutPanel Row()
        {
            return new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Padding = new Padding(8, 4, 8, 4) };
        }

        public static DataGridView Grid(params string[] columns)
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false, MultiSelect = false,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, BackgroundColor = Color.White,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowTemplate = { Height = 31 },
                BorderStyle = BorderStyle.FixedSingle, EnableHeadersVisualStyles = false
            };
            grid.ColumnHeadersDefaultCellStyle.BackColor = Accent;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(218, 232, 242);
            grid.DefaultCellStyle.SelectionForeColor = Ink;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Paper;
            for (int i = 0; i < columns.Length; i += 2)
                grid.Columns.Add(new DataGridViewTextBoxColumn
                {
                    DataPropertyName = columns[i], HeaderText = columns[i + 1], Name = columns[i],
                    SortMode = DataGridViewColumnSortMode.NotSortable
                });
            return grid;
        }

        public static DataRow Selected(DataGridView grid) => (grid.CurrentRow?.DataBoundItem as DataRowView)?.Row;

        public static bool Try(Form owner, Action operation)
        {
            try
            {
                operation();
                return true;
            }
            catch (SqlException error)
            {
                string message = error.Number >= 50000 && error.Number < 50100 ? error.Message :
                    "Операция с базой не выполнена. Проверьте подключение и настройку базы.\n\n" + error.Message;
                if (error.Errors.Cast<SqlError>().Any(item => item.Number == 4060))
                    message = "Не удалось открыть KultmostPractice. Выполните Database/CreateDatabase.sql на том же экземпляре SQL Server, который указан в App.config. Для LocalDB используйте ту же учётную запись Windows, под которой запущено приложение.\n\n" + error.Message;
                MessageBox.Show(owner, message, "База данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (InvalidOperationException error)
            {
                MessageBox.Show(owner, error.Message, "Культурный мост", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return false;
        }
    }

    internal sealed class CartLine
    {
        public int VariantId { get; set; }
        public string Product { get; set; }
        public string Format { get; set; }
        public int Quantity { get; set; }
        public int Stock { get; set; }
        public decimal Price { get; set; }
    }

    internal sealed class MainForm : Form
    {
        private readonly Database db;
        private Session session;
        private readonly List<CartLine> cart = new List<CartLine>();
        private readonly TextBox search = new TextBox { Width = 160, MaxLength = 150 };
        private readonly ComboBox category = new ComboBox { Width = 158, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox subcategory = new ComboBox { Width = 158, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox sort = new ComboBox { Width = 149, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly NumericUpDown quantity = new NumericUpDown { Minimum = 1, Maximum = 1, Width = 64 };
        private readonly Label user = Ui.Label("");
        private readonly Label status = Ui.Label("");
        private readonly Label details = Ui.Label("");
        private readonly PictureBox picture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
        private readonly DataGridView catalog = Ui.Grid("ProductName","Изделие","FormatName","Формат","CategoryName","Категория","Price","Цена, руб.","Stock","Остаток");
        private readonly Button loginButton;
        private readonly Button ordersButton;
        private readonly Button addButton;
        private readonly Button checkoutButton;
        private bool binding;
        private bool listsLoaded;

        public MainForm(Database database)
        {
            db = database;
            Text = "Культурный мост  |  Выставочная продукция";
            Font = new Font("Segoe UI", 10);
            BackColor = Ui.Paper;
            MinimumSize = new Size(860, 570);
            Size = new Size(1190, 720);
            StartPosition = FormStartPosition.CenterScreen;
            catalog.Columns["ProductName"].FillWeight = 225;
            catalog.Columns["Price"].DefaultCellStyle.Format = "N2";
            details.MaximumSize = new Size(255, 0);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(13) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);

            var top = Ui.Row();
            loginButton = Ui.Button("Войти", (_, __) => ChangeSession());
            ordersButton = Ui.Button("Заказы", (_, __) => ShowOrders());
            top.Controls.AddRange(new Control[] { Ui.Label("Каталог выставочной продукции", true), user, loginButton, ordersButton });
            layout.Controls.Add(top, 0, 0);
            var filters = Ui.Row();
            sort.Items.AddRange(new object[] { "По названию", "Сначала дешевле", "Сначала дороже" });
            sort.SelectedIndex = 0;
            var apply = Ui.Button("Найти", (_, __) => Reload());
            var reset = Ui.Button("Сбросить", (_, __) => ResetFilters());
            filters.Controls.AddRange(new Control[]
            {
                Ui.Label("Поиск"), search, Ui.Label("Категория"), category, Ui.Label("Подкатегория"), subcategory,
                sort, apply, reset, Ui.Button("Обновить", (_, __) => Reload())
            });
            layout.Controls.Add(filters, 0, 1);

            var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 275));
            main.Controls.Add(catalog, 0, 0);
            var card = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 2 };
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
            card.Controls.Add(picture, 0, 0);
            var descriptions = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            descriptions.Controls.Add(details);
            card.Controls.Add(descriptions, 0, 1);
            main.Controls.Add(card, 1, 0);
            layout.Controls.Add(main, 0, 2);

            var actions = Ui.Row();
            addButton = Ui.Button("Добавить в заказ", (_, __) => AddSelected());
            checkoutButton = Ui.Button("Оформить заказ", (_, __) => Checkout());
            actions.Controls.AddRange(new Control[] { Ui.Label("Количество"), quantity, addButton, checkoutButton, Ui.Button("Очистить заказ", (_, __) =>
            {
                cart.Clear();
                UpdateAccess();
            }) });
            layout.Controls.Add(actions, 0, 3);
            layout.Controls.Add(status, 0, 4);

            category.SelectedValueChanged += (_, __) =>
            {
                if (!binding && session != null) Ui.Try(this, () => FillSubcategories(Id(category)));
            };
            search.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && session != null) { e.SuppressKeyPress = true; Reload(); } };
            catalog.SelectionChanged += (_, __) => ShowSelected();
            Shown += (_, __) => Reload();
            FormClosed += (_, __) => picture.Image?.Dispose();
            apply.Enabled = reset.Enabled = false;
            loginButton.Click += (_, __) => { apply.Enabled = reset.Enabled = session != null; };
            UpdateAccess();
        }

        private static int Id(ComboBox combo) => combo.SelectedValue is int value ? value : 0;

        private static void BindList(ComboBox combo, DataTable data, string key, string label)
        {
            var all = data.NewRow();
            all[key] = 0;
            all[label] = "Все";
            data.Rows.InsertAt(all, 0);
            combo.DisplayMember = label;
            combo.ValueMember = key;
            combo.DataSource = data;
        }

        private void FillSubcategories(int categoryId)
        {
            BindList(subcategory, db.Subcategories(categoryId), "SubcategoryID", "SubcategoryName");
        }

        private void Reload()
        {
            status.Text = "Загрузка каталога…";
            bool loaded = Ui.Try(this, () =>
            {
                db.PrepareLocalDatabase();
                if (!listsLoaded)
                {
                    binding = true;
                    try
                    {
                        BindList(category, db.Categories(), "CategoryID", "CategoryName");
                        FillSubcategories(0);
                        listsLoaded = true;
                    }
                    finally { binding = false; }
                }
                catalog.DataSource = db.Catalog(session == null ? "" : search.Text.Trim(),
                    session == null ? 0 : Id(category), session == null ? 0 : Id(subcategory), session == null ? 0 : sort.SelectedIndex);
                status.Text = catalog.Rows.Count > 0 ? "Позиций в каталоге: " + catalog.Rows.Count :
                    "Товары по заданным условиям не найдены.";
            });
            if (!loaded) status.Text = "Не удалось обновить каталог. Проверьте базу и нажмите «Обновить».";
            ShowSelected();
        }

        private void ResetFilters()
        {
            search.Clear();
            if (listsLoaded && category.SelectedIndex != 0) category.SelectedIndex = 0;
            if (listsLoaded) subcategory.SelectedIndex = 0;
            sort.SelectedIndex = 0;
            Reload();
        }

        private void ChangeSession()
        {
            if (session != null)
            {
                if (cart.Count > 0 && MessageBox.Show(this, "Выйти и очистить текущий заказ?", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                session = null;
                cart.Clear();
                UpdateAccess();
                ResetFilters();
                return;
            }

            using (var dialog = new Form { Text = "Вход", Size = new Size(375, 175), FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, Font = Font })
            {
                var row = Ui.Row();
                var input = new TextBox { Width = 195, MaxLength = 50 };
                var enter = Ui.Button("Войти", (_, __) =>
                {
                    if (string.IsNullOrWhiteSpace(input.Text))
                    {
                        MessageBox.Show(dialog, "Введите логин.");
                        input.Focus();
                        return;
                    }
                    Ui.Try(dialog, () =>
                    {
                        Session found = db.Login(input.Text.Trim());
                        if (found == null) MessageBox.Show(dialog, "Пользователь с таким логином не найден.");
                        else
                        {
                            session = found;
                            dialog.DialogResult = DialogResult.OK;
                        }
                    });
                });
                var cancel = Ui.Button("Отмена", (_, __) => dialog.DialogResult = DialogResult.Cancel);
                row.Controls.AddRange(new Control[] { Ui.Label("Логин"), input, enter, cancel });
                dialog.Controls.Add(row);
                dialog.AcceptButton = enter;
                dialog.CancelButton = cancel;
                dialog.ShowDialog(this);
            }
            UpdateAccess();
        }

        private void UpdateAccess()
        {
            user.Text = session == null ? "Гость" : session.Name + " · " + session.Role;
            loginButton.Text = session == null ? "Войти" : "Выйти";
            search.Enabled = category.Enabled = subcategory.Enabled = sort.Enabled = session != null;
            ordersButton.Visible = session?.CanManageOrders == true;
            checkoutButton.Enabled = session != null && cart.Count > 0;
            checkoutButton.Text = "Оформить заказ (" + cart.Sum(item => item.Quantity) + ")";
            UpdateQuantity();
        }

        private void UpdateQuantity()
        {
            var row = Ui.Selected(catalog);
            int stock = row?.Field<int>("Stock") ?? 0;
            int existing = row == null ? 0 : cart.FirstOrDefault(item => item.VariantId == row.Field<int>("VariantID"))?.Quantity ?? 0;
            int available = stock - existing;
            quantity.Maximum = Math.Max(1, available);
            addButton.Enabled = quantity.Enabled = session != null && available > 0;
        }

        private void ShowSelected()
        {
            var row = Ui.Selected(catalog);
            var previous = picture.Image;
            picture.Image = null;
            previous?.Dispose();
            if (row == null)
            {
                details.Text = "Выберите позицию в каталоге.";
            }
            else
            {
                details.Text = row.Field<string>("ProductName") + "\n" +
                    row.Field<string>("ManufacturerName") + " · " + row.Field<string>("Material") + "\n\n" +
                    row.Field<string>("Description");
                string relative = row.Field<string>("ImagePath");
                if (!string.IsNullOrEmpty(relative))
                {
                    try
                    {
                        string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Images")) + Path.DirectorySeparatorChar;
                        string full = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relative));
                        if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                        {
                            using (var source = Image.FromFile(full))
                                picture.Image = new Bitmap(source);
                        }
                    }
                    catch (Exception error) when (error is ArgumentException || error is IOException ||
                        error is UnauthorizedAccessException || error is OutOfMemoryException || error is NotSupportedException)
                    {
                        // An unreadable optional image must not prevent use of the catalog.
                    }
                }
                if (picture.Image == null)
                {
                    var fallback = new Bitmap(420, 285);
                    using (var graphics = Graphics.FromImage(fallback))
                    using (var brush = new SolidBrush(Ui.Accent))
                    using (var textFont = new Font("Segoe UI", 20))
                    using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    {
                        graphics.Clear(Ui.Paper);
                        graphics.DrawString("ВЫСТАВОЧНАЯ\nПРОДУКЦИЯ", textFont, brush, new RectangleF(0, 0, 420, 285), format);
                    }
                    picture.Image = fallback;
                }
            }
            UpdateQuantity();
        }

        private void AddSelected()
        {
            var row = Ui.Selected(catalog);
            if (session == null || row == null) return;
            int id = row.Field<int>("VariantID");
            var item = cart.FirstOrDefault(entry => entry.VariantId == id);
            int requested = (item?.Quantity ?? 0) + Decimal.ToInt32(quantity.Value);
            if (requested > row.Field<int>("Stock"))
            {
                MessageBox.Show(this, "Доступного количества недостаточно.");
                return;
            }
            if (item == null)
            {
                item = new CartLine { VariantId = id, Product = row.Field<string>("ProductName"),
                    Format = row.Field<string>("FormatName") };
                cart.Add(item);
            }
            item.Quantity = requested;
            item.Price = row.Field<decimal>("Price");
            item.Stock = row.Field<int>("Stock");
            UpdateAccess();
            status.Text = "В заказ добавлено: " + item.Product + ", " + item.Format + ".";
        }

        private void Checkout()
        {
            if (session == null || cart.Count == 0) return;
            Ui.Try(this, () =>
            {
                using (var form = new CheckoutForm(db, session, cart))
                {
                    if (form.ShowDialog(this) == DialogResult.OK)
                    {
                        cart.Clear();
                        UpdateAccess();
                        Reload();
                        status.Text = "Заказ № " + form.OrderId + " сохранён.";
                    }
                }
            });
        }

        private void ShowOrders()
        {
            if (session?.CanManageOrders != true) return;
            using (var form = new OrdersForm(db, session))
            {
                if (form.ShowDialog(this) == DialogResult.Retry)
                {
                    catalog.Focus();
                    status.Text = "Выберите позиции каталога и нажмите «Оформить заказ».";
                }
                else Reload();
            }
        }
    }
}
