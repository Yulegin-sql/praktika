using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace KultmostApp
{
    internal sealed class CheckoutForm : Form
    {
        private readonly Database db;
        private readonly Session session;
        private readonly List<CartLine> lines;
        private readonly ComboBox client = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 285 };
        private readonly NumericUpDown quantity = new NumericUpDown { Minimum = 1, Maximum = 1, Width = 65 };
        private readonly Label total = Ui.Label("");
        private readonly DataGridView items = Ui.Grid("ProductName","Изделие","FormatName","Формат","Quantity","Количество",
            "UnitPrice","Цена, руб.","LineTotal","Сумма, руб.");
        private readonly Button save;

        public int OrderId { get; private set; }

        public CheckoutForm(Database database, Session activeUser, IEnumerable<CartLine> source)
        {
            db = database;
            session = activeUser;
            lines = source.Select(x => new CartLine
            {
                VariantId = x.VariantId, Product = x.Product, Format = x.Format,
                Quantity = x.Quantity, Stock = x.Stock, Price = x.Price
            }).ToList();

            Text = "Оформление заказа";
            Font = new Font("Segoe UI", 10);
            BackColor = Ui.Paper;
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(730, 410);
            Size = new Size(890, 520);
            var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(panel);
            var header = Ui.Row();
            client.DisplayMember = "FullName";
            client.ValueMember = "ClientID";
            client.DataSource = db.Clients();
            client.SelectedIndex = -1;
            header.Controls.AddRange(new Control[] { Ui.Label("Клиент"), client, Ui.Button("Новый клиент", (_, __) => AddClient()) });
            panel.Controls.Add(header, 0, 0);
            items.Columns["ProductName"].FillWeight = 220;
            items.Columns["UnitPrice"].DefaultCellStyle.Format = "N2";
            items.Columns["LineTotal"].DefaultCellStyle.Format = "N2";
            items.SelectionChanged += (_, __) =>
            {
                var selected = SelectedLine();
                if (selected == null) return;
                quantity.Maximum = Math.Max(1, selected.Stock);
                quantity.Value = selected.Quantity;
            };
            panel.Controls.Add(items, 0, 1);
            var buttons = Ui.Row();
            save = Ui.Button("Подтвердить", (_, __) => Save());
            var close = Ui.Button("Отмена", (_, __) => DialogResult = DialogResult.Cancel);
            close.DialogResult = DialogResult.Cancel;
            CancelButton = close;
            buttons.Controls.AddRange(new Control[]
            {
                Ui.Label("Количество"),quantity,Ui.Button("Применить", (_, __) => ApplyQuantity()),
                Ui.Button("Убрать позицию", (_, __) =>
                {
                    var selected = SelectedLine();
                    if (selected != null) { lines.Remove(selected); RefreshItems(); }
                }),
                total,save,close
            });
            panel.Controls.Add(buttons, 0, 2);
            RefreshItems();
        }

        private CartLine SelectedLine()
        {
            var row = Ui.Selected(items);
            return row == null ? null : lines.FirstOrDefault(x => x.VariantId == row.Field<int>("VariantID"));
        }

        private void AddClient()
        {
            using (var dialog = new Form { Text = "Новый клиент", Font = Font, Size = new Size(460, 245),
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false })
            {
                var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(12) };
                fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
                fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                var lastName = new TextBox { Dock = DockStyle.Fill, MaxLength = 50 };
                var firstName = new TextBox { Dock = DockStyle.Fill, MaxLength = 50 };
                var patronymic = new TextBox { Dock = DockStyle.Fill, MaxLength = 50 };
                fields.Controls.Add(Ui.Label("Фамилия"), 0, 0);
                fields.Controls.Add(lastName, 1, 0);
                fields.Controls.Add(Ui.Label("Имя"), 0, 1);
                fields.Controls.Add(firstName, 1, 1);
                fields.Controls.Add(Ui.Label("Отчество"), 0, 2);
                fields.Controls.Add(patronymic, 1, 2);
                var actions = Ui.Row();
                var confirm = Ui.Button("Сохранить", (_, __) =>
                {
                    if (string.IsNullOrWhiteSpace(lastName.Text) || string.IsNullOrWhiteSpace(firstName.Text))
                    {
                        MessageBox.Show(dialog, "Укажите фамилию и имя клиента.");
                        return;
                    }
                    int newId = 0;
                    if (Ui.Try(dialog, () => newId = db.AddClient(lastName.Text.Trim(), firstName.Text.Trim(), patronymic.Text.Trim())))
                    {
                        dialog.DialogResult = DialogResult.OK;
                        Ui.Try(this, () =>
                        {
                            client.DataSource = db.Clients();
                            client.SelectedValue = newId;
                        });
                    }
                });
                var cancel = Ui.Button("Отмена", (_, __) => dialog.DialogResult = DialogResult.Cancel);
                cancel.DialogResult = DialogResult.Cancel;
                actions.Controls.AddRange(new Control[] { confirm, cancel });
                fields.Controls.Add(actions, 1, 3);
                dialog.Controls.Add(fields);
                dialog.AcceptButton = confirm;
                dialog.CancelButton = cancel;
                dialog.ShowDialog(this);
            }
        }

        private void ApplyQuantity()
        {
            var selected = SelectedLine();
            if (selected == null) return;
            selected.Quantity = Decimal.ToInt32(quantity.Value);
            RefreshItems(selected.VariantId);
        }

        private void RefreshItems(int selectedId = 0)
        {
            var table = new DataTable();
            table.Columns.Add("VariantID", typeof(int));
            table.Columns.Add("ProductName", typeof(string));
            table.Columns.Add("FormatName", typeof(string));
            table.Columns.Add("Quantity", typeof(int));
            table.Columns.Add("UnitPrice", typeof(decimal));
            table.Columns.Add("LineTotal", typeof(decimal));
            foreach (var item in lines)
                table.Rows.Add(item.VariantId, item.Product, item.Format, item.Quantity, item.Price, item.Quantity * item.Price);
            items.DataSource = table;
            foreach (DataGridViewRow row in items.Rows)
                if ((row.DataBoundItem as DataRowView)?.Row.Field<int>("VariantID") == selectedId)
                {
                    items.CurrentCell = row.Cells[0];
                    break;
                }
            total.Text = "Итого: " + lines.Sum(item => item.Price * item.Quantity).ToString("N2") + " руб.";
            save.Enabled = lines.Count > 0;
        }

        private void Save()
        {
            if (!(client.SelectedValue is int clientId) || lines.Count == 0)
            {
                MessageBox.Show(this, "Выберите клиента и добавьте хотя бы одну позицию.");
                return;
            }
            // Don't silently ignore a quantity typed in the selected row.
            var selected = SelectedLine();
            if (selected != null && selected.Quantity != Decimal.ToInt32(quantity.Value))
            {
                ApplyQuantity();
                MessageBox.Show(this, "Количество и сумма обновлены. Проверьте заказ и подтвердите его.");
                return;
            }
            var table = new DataTable();
            table.Columns.Add("VariantID", typeof(int));
            table.Columns.Add("Quantity", typeof(int));
            table.Columns.Add("ExpectedPrice", typeof(decimal));
            foreach (var item in lines) table.Rows.Add(item.VariantId, item.Quantity, item.Price);
            Ui.Try(this, () =>
            {
                OrderId = db.SaveOrder(session, clientId, table);
                DialogResult = DialogResult.OK;
            });
        }
    }

    internal sealed class OrdersForm : Form
    {
        private readonly Database db;
        private readonly Session session;
        private readonly DateTimePicker from = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 114 };
        private readonly DateTimePicker to = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 114, MaxDate = new DateTime(2099,12,31) };
        private readonly DataGridView orders = Ui.Grid("OrderID","№ заказа","FullName","Клиент","OrderDate","Дата и время","Total","Сумма, руб.");
        private readonly DataGridView items = Ui.Grid("ProductName","Изделие","FormatName","Формат","Quantity","Количество",
            "UnitPrice","Цена, руб.","LineTotal","Сумма, руб.");
        private readonly Label composition = Ui.Label("Состав заказа");
        private bool binding;
        private readonly Button removeOrder;
        private readonly Button removeItem;
        private readonly Button changeDate;

        public OrdersForm(Database database, Session activeUser)
        {
            db = database;
            session = activeUser;
            Text = "Управление заказами";
            Font = new Font("Segoe UI", 10);
            BackColor = Ui.Paper;
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(800, 540);
            Size = new Size(1050, 680);
            from.Value = DateTime.Today.AddMonths(-1);
            to.Value = DateTime.Today;
            var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(12) };
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(panel);

            var filters = Ui.Row();
            filters.Controls.AddRange(new Control[] { Ui.Label("Дата с"),from,Ui.Label("по"),to,
                Ui.Button("Обновить список", (_, __) => RefreshOrders()) });
            panel.Controls.Add(filters, 0, 0);
            orders.Columns["FullName"].FillWeight = 200;
            orders.Columns["OrderDate"].DefaultCellStyle.Format = "dd.MM.yyyy HH:mm";
            orders.Columns["Total"].DefaultCellStyle.Format = "N2";
            orders.SelectionChanged += (_, __) => { if (!binding) RefreshItems(); };
            panel.Controls.Add(orders, 0, 1);
            panel.Controls.Add(composition, 0, 2);
            items.Columns["ProductName"].FillWeight = 220;
            items.Columns["UnitPrice"].DefaultCellStyle.Format = "N2";
            items.Columns["LineTotal"].DefaultCellStyle.Format = "N2";
            panel.Controls.Add(items, 0, 3);

            removeOrder = Ui.Button("Удалить заказ", (_, __) => DeleteOrder());
            removeItem = Ui.Button("Удалить позицию", (_, __) => DeleteItem());
            changeDate = Ui.Button("Изменить дату", (_, __) => EditDate());
            removeItem.Visible = changeDate.Visible = session.IsAdmin;
            removeOrder.Visible = session.CanManageOrders;
            items.SelectionChanged += (_, __) => UpdateButtons();
            var actions = Ui.Row();
            actions.Controls.AddRange(new Control[]
            {
                Ui.Button("Добавить заказ", (_, __) => DialogResult = DialogResult.Retry),
                removeOrder, removeItem, changeDate, Ui.Button("Закрыть", (_, __) => Close())
            });
            panel.Controls.Add(actions, 0, 4);
            UpdateButtons();
            Shown += (_, __) => RefreshOrders();
        }

        private void UpdateButtons()
        {
            // Binding can notify selection before all controls have been created.
            if (removeOrder == null) return;
            bool hasOrder = Ui.Selected(orders) != null;
            removeOrder.Enabled = hasOrder && session.CanManageOrders;
            changeDate.Enabled = hasOrder && session.IsAdmin;
            removeItem.Enabled = hasOrder && Ui.Selected(items) != null && session.IsAdmin;
        }

        private void RefreshOrders(int selection = 0)
        {
            if (from.Value.Date > to.Value.Date)
            {
                MessageBox.Show(this, "Начало периода должно быть не позже окончания.");
                return;
            }

            Ui.Try(this, () =>
            {
                binding = true;
                try
                {
                    orders.DataSource = db.Orders(from.Value.Date, to.Value.Date.AddDays(1));
                    foreach (DataGridViewRow row in orders.Rows)
                        if ((row.DataBoundItem as DataRowView)?.Row.Field<int>("OrderID") == selection)
                        {
                            orders.CurrentCell = row.Cells[0];
                            break;
                        }
                }
                finally { binding = false; }
                RefreshItems();
            });
        }

        private void RefreshItems()
        {
            var row = Ui.Selected(orders);
            items.DataSource = null;
            composition.Text = "Состав заказа";
            if (row != null)
                Ui.Try(this, () =>
                {
                    int id = row.Field<int>("OrderID");
                    items.DataSource = db.Items(id);
                    composition.Text = "Состав заказа № " + id;
                });
            UpdateButtons();
        }

        private bool Confirm(string prompt) =>
            MessageBox.Show(this,prompt,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question) == DialogResult.Yes;

        private void DeleteOrder()
        {
            var row = Ui.Selected(orders);
            if (!session.CanManageOrders || row == null) return;
            int id = row.Field<int>("OrderID");
            if (!Confirm("Удалить заказ № " + id + " и вернуть изделия на остаток?")) return;
            Ui.Try(this, () => db.RemoveOrder(session, id));
            RefreshOrders();
        }

        private void DeleteItem()
        {
            var order = Ui.Selected(orders);
            var line = Ui.Selected(items);
            if (!session.IsAdmin || order == null || line == null) return;
            if (items.Rows.Count <= 1)
            {
                MessageBox.Show(this, "Последнюю позицию можно удалить только вместе с заказом.");
                return;
            }
            if (!Confirm("Удалить эту позицию и вернуть количество на остаток?")) return;
            int id = order.Field<int>("OrderID");
            Ui.Try(this, () => db.RemoveItem(session, id, line.Field<int>("VariantID")));
            RefreshOrders(id);
        }

        private void EditDate()
        {
            var row = Ui.Selected(orders);
            if (!session.IsAdmin || row == null) return;
            int id = row.Field<int>("OrderID");
            using (var dialog = new Form { Text = "Дата заказа № " + id, Size = new Size(355, 155), Font = Font,
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                MinimizeBox = false, MaximizeBox = false })
            {
                DateTime date = row.Field<DateTime>("OrderDate");
                var picker = new DateTimePicker { Value = date, Format = DateTimePickerFormat.Short, Width = 130 };
                var save = Ui.Button("Сохранить", (_, __) =>
                {
                    if (Ui.Try(dialog, () => db.ChangeDate(session, id, picker.Value.Date.Add(date.TimeOfDay))))
                        dialog.DialogResult = DialogResult.OK;
                });
                var close = Ui.Button("Отмена", (_, __) => dialog.DialogResult = DialogResult.Cancel);
                close.DialogResult = DialogResult.Cancel;
                dialog.AcceptButton = save;
                dialog.CancelButton = close;
                var bar = Ui.Row();
                bar.Controls.AddRange(new Control[] { picker, save, close });
                dialog.Controls.Add(bar);
                if (dialog.ShowDialog(this) == DialogResult.OK) RefreshOrders(id);
            }
        }
    }
}
