using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace KsenonSklad
{
    public class MainForm : Form
    {
        private readonly DataGridView gridStock = NewGrid(true);
        private readonly DataGridView gridDocs = NewGrid(true);
        private readonly DataGridView gridLines = NewGrid(true);
        private readonly DataGridView gridReport = NewGrid(true);
        private readonly TextBox txtSearch = new TextBox { Width = 200 };
        private readonly DateTimePicker dtFrom = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Width = 110,
            Value = DateTime.Today.AddMonths(-1)
        };
        private readonly DateTimePicker dtTo = new DateTimePicker
        {
            Format = DateTimePickerFormat.Short,
            Width = 110,
            Value = DateTime.Today
        };

        private bool CanEdit => Db.CurrentRole != "Кладовщик";
        private bool IsAdmin => Db.CurrentRole == "Администратор";

        public MainForm()
        {
            Text = "Складской учёт ООО «Ксенон+» — " + Db.CurrentUser + " (" + Db.CurrentRole + ")";
            ClientSize = new Size(1000, 600);
            StartPosition = FormStartPosition.CenterScreen;

            var tabs = new TabControl { Dock = DockStyle.Fill };
            tabs.TabPages.Add(CreateStockPage());
            tabs.TabPages.Add(CreateProductsPage());
            tabs.TabPages.Add(CreateContractorsPage());
            tabs.TabPages.Add(CreateDocumentsPage());
            tabs.TabPages.Add(CreateReportsPage());
            tabs.SelectedIndexChanged += (s, e) =>
            {
                if (tabs.SelectedIndex == 0) LoadStock();
            };
            Controls.Add(tabs);

            LoadStock();
            LoadDocuments();
        }

        // ---------- Вспомогательные методы ----------

        private static DataGridView NewGrid(bool readOnly)
        {
            return new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = readOnly,
                AllowUserToAddRows = !readOnly,
                AllowUserToDeleteRows = !readOnly,
                MultiSelect = false,
                SelectionMode = readOnly
                    ? DataGridViewSelectionMode.FullRowSelect
                    : DataGridViewSelectionMode.RowHeaderSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White
            };
        }

        private static FlowLayoutPanel NewPanel()
        {
            return new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(4) };
        }

        private static Button NewButton(string text, EventHandler onClick)
        {
            var button = new Button { Text = text, AutoSize = true, Height = 28 };
            button.Click += onClick;
            return button;
        }

        private static Label NewLabel(string text)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(3, 9, 3, 0) };
        }

        private static DataGridViewTextBoxColumn TextColumn(string field, string header)
        {
            return new DataGridViewTextBoxColumn { DataPropertyName = field, HeaderText = header };
        }

        private static void Safe(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void ExportCsv(DataGridView grid)
        {
            using (var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "report.csv" })
            {
                if (dialog.ShowDialog() != DialogResult.OK) return;

                var columns = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToList();
                var text = new StringBuilder();
                text.AppendLine(string.Join(";", columns.Select(c => c.HeaderText)));
                foreach (DataGridViewRow row in grid.Rows)
                {
                    if (row.IsNewRow) continue;
                    text.AppendLine(string.Join(";",
                        columns.Select(c => Convert.ToString(row.Cells[c.Index].Value))));
                }
                Safe(() => File.WriteAllText(dialog.FileName, text.ToString(), new UTF8Encoding(true)));
            }
        }

        // ---------- Вкладка «Остатки» ----------

        private TabPage CreateStockPage()
        {
            var page = new TabPage("Остатки");
            var panel = NewPanel();
            panel.Controls.Add(NewLabel("Поиск:"));
            panel.Controls.Add(txtSearch);
            panel.Controls.Add(NewButton("Найти", (s, e) => LoadStock()));
            panel.Controls.Add(NewButton("Экспорт в CSV", (s, e) => ExportCsv(gridStock)));
            panel.Controls.Add(NewLabel("Цветом выделены товары ниже минимального остатка"));

            gridStock.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                var view = gridStock.Rows[e.RowIndex].DataBoundItem as DataRowView;
                if (view != null && Convert.ToInt32(view["Остаток"]) < Convert.ToInt32(view["Минимум"]))
                    e.CellStyle.BackColor = Color.MistyRose;
            };

            page.Controls.Add(gridStock);
            page.Controls.Add(panel);
            return page;
        }

        private void LoadStock()
        {
            Safe(() => gridStock.DataSource = Db.Query(
                @"SELECT Article AS [Артикул], Name AS [Наименование], Unit AS [Единица],
                         Price AS [Цена], Stock AS [Остаток], MinStock AS [Минимум]
                  FROM vStock
                  WHERE Name LIKE @search OR Article LIKE @search
                  ORDER BY Name",
                new SqlParameter("@search", "%" + txtSearch.Text.Trim() + "%")));
        }

        // ---------- Вкладки справочников ----------

        private TabPage CreateProductsPage()
        {
            return CreateDictionaryPage("Товары",
                "SELECT Id, Article, Name, Unit, Price, MinStock FROM Products ORDER BY Name",
                TextColumn("Article", "Артикул"),
                TextColumn("Name", "Наименование"),
                TextColumn("Unit", "Единица"),
                TextColumn("Price", "Цена продажи"),
                TextColumn("MinStock", "Минимальный остаток"));
        }

        private TabPage CreateContractorsPage()
        {
            var kind = new DataGridViewComboBoxColumn { DataPropertyName = "Kind", HeaderText = "Тип" };
            kind.Items.AddRange("Поставщик", "Покупатель");

            return CreateDictionaryPage("Контрагенты",
                "SELECT Id, Name, Inn, Address, Phone, Kind FROM Contractors ORDER BY Name",
                TextColumn("Name", "Наименование"),
                TextColumn("Inn", "ИНН"),
                TextColumn("Address", "Адрес"),
                TextColumn("Phone", "Телефон"),
                kind);
        }

        private TabPage CreateDictionaryPage(string title, string selectSql,
            params DataGridViewColumn[] columns)
        {
            var page = new TabPage(title);
            var grid = NewGrid(!CanEdit);
            grid.AutoGenerateColumns = false;
            grid.Columns.AddRange(columns);
            grid.DataError += (s, e) =>
            {
                MessageBox.Show("Введено некорректное значение.", "Ошибка ввода",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.ThrowException = false;
            };

            var adapter = new SqlDataAdapter(selectSql, Db.ConnectionString);
            var builder = new SqlCommandBuilder(adapter);
            var table = new DataTable();
            Action reload = () => Safe(() =>
            {
                table.Clear();
                adapter.Fill(table);
            });
            grid.DataSource = table;
            reload();

            var panel = NewPanel();
            if (CanEdit)
            {
                panel.Controls.Add(NewButton("Сохранить изменения", (s, e) => Safe(() =>
                {
                    Validate();
                    grid.EndEdit();
                    BindingContext[table].EndCurrentEdit();
                    adapter.Update(table);
                    reload();
                    MessageBox.Show("Изменения сохранены.", title);
                })));
                panel.Controls.Add(NewButton("Отменить изменения", (s, e) => reload()));
                panel.Controls.Add(NewLabel(
                    "Новая запись — в последней строке; удаление — выделить строку слева и нажать Delete"));
            }
            else
            {
                panel.Controls.Add(NewButton("Обновить", (s, e) => reload()));
                panel.Controls.Add(NewLabel("Только просмотр"));
            }

            page.Controls.Add(grid);
            page.Controls.Add(panel);
            return page;
        }

        // ---------- Вкладка «Документы» ----------

        private TabPage CreateDocumentsPage()
        {
            var page = new TabPage("Документы");
            var panel = NewPanel();
            panel.Controls.Add(NewButton("Новое поступление", (s, e) => NewDocument("Поступление")));

            var btnSale = NewButton("Новая реализация", (s, e) => NewDocument("Реализация"));
            btnSale.Enabled = CanEdit;
            panel.Controls.Add(btnSale);

            var btnDelete = NewButton("Удалить документ", (s, e) => DeleteDocument());
            btnDelete.Enabled = IsAdmin;
            panel.Controls.Add(btnDelete);

            panel.Controls.Add(NewButton("Обновить", (s, e) => LoadDocuments()));

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            split.Panel1.Controls.Add(gridDocs);
            split.Panel2.Controls.Add(gridLines);
            gridDocs.SelectionChanged += (s, e) => LoadLines();

            page.Controls.Add(split);
            page.Controls.Add(panel);
            return page;
        }

        private void LoadDocuments()
        {
            Safe(() => gridDocs.DataSource = Db.Query(
                @"SELECT d.Id AS [Номер], d.DocDate AS [Дата], d.DocType AS [Вид],
                         c.Name AS [Контрагент],
                         ISNULL(SUM(l.Quantity * l.Price), 0) AS [Сумма],
                         d.UserName AS [Автор]
                  FROM Documents d
                  JOIN Contractors c ON c.Id = d.ContractorId
                  LEFT JOIN DocumentLines l ON l.DocumentId = d.Id
                  GROUP BY d.Id, d.DocDate, d.DocType, c.Name, d.UserName
                  ORDER BY d.Id DESC"));
            LoadLines();
        }

        private int? SelectedDocumentId()
        {
            var view = gridDocs.CurrentRow == null ? null : gridDocs.CurrentRow.DataBoundItem as DataRowView;
            return view == null ? (int?)null : Convert.ToInt32(view["Номер"]);
        }

        private void LoadLines()
        {
            int? id = SelectedDocumentId();
            if (id == null)
            {
                gridLines.DataSource = null;
                return;
            }

            Safe(() => gridLines.DataSource = Db.Query(
                @"SELECT p.Article AS [Артикул], p.Name AS [Товар], l.Quantity AS [Количество],
                         l.Price AS [Цена], l.Quantity * l.Price AS [Сумма]
                  FROM DocumentLines l
                  JOIN Products p ON p.Id = l.ProductId
                  WHERE l.DocumentId = @id",
                new SqlParameter("@id", id.Value)));
        }

        private void NewDocument(string docType)
        {
            Safe(() =>
            {
                using (var form = new DocumentForm(docType))
                {
                    if (form.ShowDialog(this) == DialogResult.OK)
                    {
                        LoadDocuments();
                        LoadStock();
                    }
                }
            });
        }

        private void DeleteDocument()
        {
            int? id = SelectedDocumentId();
            if (id == null) return;
            if (MessageBox.Show("Удалить документ № " + id + "?", "Подтверждение",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            Safe(() =>
            {
                using (var connection = new SqlConnection(Db.ConnectionString))
                {
                    connection.Open();
                    using (var transaction = connection.BeginTransaction())
                    {
                        var delete = new SqlCommand("DELETE FROM Documents WHERE Id = @id",
                            connection, transaction);
                        delete.Parameters.AddWithValue("@id", id.Value);
                        delete.ExecuteNonQuery();

                        var check = new SqlCommand("SELECT ISNULL(MIN(Stock), 0) FROM vStock",
                            connection, transaction);
                        if (Convert.ToInt32(check.ExecuteScalar()) < 0)
                        {
                            transaction.Rollback();
                            MessageBox.Show(
                                "Удаление невозможно: товар из этого поступления уже продан.",
                                "Контроль остатков", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        transaction.Commit();
                    }
                }
                LoadDocuments();
                LoadStock();
            });
        }

        // ---------- Вкладка «Отчёты» ----------

        private TabPage CreateReportsPage()
        {
            var page = new TabPage("Отчёты");
            var panel = NewPanel();
            panel.Controls.Add(NewLabel("Период с"));
            panel.Controls.Add(dtFrom);
            panel.Controls.Add(NewLabel("по"));
            panel.Controls.Add(dtTo);
            panel.Controls.Add(NewButton("Топ-5 по выручке", (s, e) => ShowReport(
                @"SELECT TOP 5 p.Name AS [Товар], SUM(l.Quantity) AS [Продано],
                         SUM(l.Quantity * l.Price) AS [Выручка]
                  FROM DocumentLines l
                  JOIN Documents d ON d.Id = l.DocumentId
                  JOIN Products p ON p.Id = l.ProductId
                  WHERE d.DocType = N'Реализация' AND d.DocDate BETWEEN @from AND @to
                  GROUP BY p.Name
                  ORDER BY [Выручка] DESC")));
            panel.Controls.Add(NewButton("Обороты товаров", (s, e) => ShowReport(
                @"SELECT p.Name AS [Товар],
                         SUM(CASE WHEN d.DocType = N'Поступление' THEN l.Quantity ELSE 0 END) AS [Приход],
                         SUM(CASE WHEN d.DocType = N'Реализация' THEN l.Quantity ELSE 0 END) AS [Расход]
                  FROM DocumentLines l
                  JOIN Documents d ON d.Id = l.DocumentId
                  JOIN Products p ON p.Id = l.ProductId
                  WHERE d.DocDate BETWEEN @from AND @to
                  GROUP BY p.Name
                  ORDER BY p.Name")));
            panel.Controls.Add(NewButton("Требуется закупка", (s, e) => ShowReport(
                @"SELECT Article AS [Артикул], Name AS [Товар], Stock AS [Остаток],
                         MinStock AS [Минимум], MinStock - Stock AS [Не хватает]
                  FROM vStock
                  WHERE Stock < MinStock AND @from <= @to
                  ORDER BY Name")));
            panel.Controls.Add(NewButton("Экспорт в CSV", (s, e) => ExportCsv(gridReport)));

            page.Controls.Add(gridReport);
            page.Controls.Add(panel);
            return page;
        }

        private void ShowReport(string sql)
        {
            if (dtFrom.Value.Date > dtTo.Value.Date)
            {
                MessageBox.Show("Начало периода позже его окончания.", "Отчёты",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Safe(() => gridReport.DataSource = Db.Query(sql,
                new SqlParameter("@from", dtFrom.Value.Date),
                new SqlParameter("@to", dtTo.Value.Date)));
        }
    }
}