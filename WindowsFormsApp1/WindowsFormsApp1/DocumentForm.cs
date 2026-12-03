using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace KsenonSklad
{
    public class DocumentForm : Form
    {
        private readonly string docType;
        private readonly DataTable products;
        private readonly DataTable lines = new DataTable();

        private readonly DateTimePicker dtDate = new DateTimePicker
        {
            Left = 110,
            Top = 12,
            Width = 120,
            Format = DateTimePickerFormat.Short
        };
        private readonly ComboBox cbContractor = new ComboBox
        {
            Left = 110,
            Top = 44,
            Width = 350,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        private readonly DataGridView grid = new DataGridView
        {
            Left = 12,
            Top = 80,
            Width = 610,
            Height = 280,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            AutoGenerateColumns = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White
        };
        private readonly Label lblTotal = new Label
        {
            Left = 12,
            Top = 376,
            AutoSize = true,
            Text = "Итого: 0,00 руб.",
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left
        };

        public DocumentForm(string docType)
        {
            this.docType = docType;
            bool isReceipt = docType == "Поступление";

            Text = isReceipt ? "Поступление товаров" : "Реализация товаров";
            ClientSize = new Size(634, 412);
            MinimumSize = new Size(500, 350);
            StartPosition = FormStartPosition.CenterParent;

            products = Db.Query("SELECT Id, Name, Price FROM Products ORDER BY Name");

            cbContractor.DisplayMember = "Name";
            cbContractor.ValueMember = "Id";
            cbContractor.DataSource = Db.Query(
                "SELECT Id, Name FROM Contractors WHERE Kind = @kind ORDER BY Name",
                new SqlParameter("@kind", isReceipt ? "Поставщик" : "Покупатель"));

            lines.Columns.Add("ProductId", typeof(int));
            lines.Columns.Add("Quantity", typeof(int));
            lines.Columns.Add("Price", typeof(decimal));
            lines.ColumnChanged += (s, e) => UpdateTotal();
            lines.RowChanged += (s, e) => UpdateTotal();
            lines.RowDeleted += (s, e) => UpdateTotal();

            grid.Columns.Add(new DataGridViewComboBoxColumn
            {
                Name = "ProductId",
                DataPropertyName = "ProductId",
                HeaderText = "Товар",
                DataSource = products,
                DisplayMember = "Name",
                ValueMember = "Id",
                FillWeight = 55
            });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Quantity",
                DataPropertyName = "Quantity",
                HeaderText = "Количество",
                FillWeight = 20
            });
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Price",
                DataPropertyName = "Price",
                HeaderText = "Цена",
                FillWeight = 25
            });
            grid.DataSource = lines;
            grid.CellValueChanged += FillPrice;
            grid.DataError += (s, e) =>
            {
                MessageBox.Show("Введите число.", "Ошибка ввода",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.ThrowException = false;
            };

            var btnSave = new Button
            {
                Text = "Провести",
                Left = 432,
                Top = 372,
                Width = 90,
                Height = 28,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right
            };
            var btnCancel = new Button
            {
                Text = "Отмена",
                Left = 532,
                Top = 372,
                Width = 90,
                Height = 28,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right
            };
            btnSave.Click += (s, e) => Save();
            btnCancel.Click += (s, e) => Close();

            Controls.AddRange(new Control[]
            {
                new Label { Text = "Дата:", Left = 12, Top = 15, AutoSize = true },
                new Label { Text = isReceipt ? "Поставщик:" : "Покупатель:", Left = 12, Top = 47, AutoSize = true },
                dtDate, cbContractor, grid, lblTotal, btnSave, btnCancel
            });
        }

        private void FillPrice(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || grid.Columns[e.ColumnIndex].Name != "ProductId") return;

            object id = grid.Rows[e.RowIndex].Cells["ProductId"].Value;
            if (id == null || id == DBNull.Value) return;

            DataRow[] found = products.Select("Id = " + id);
            if (found.Length > 0)
                grid.Rows[e.RowIndex].Cells["Price"].Value = found[0]["Price"];
        }

        private void UpdateTotal()
        {
            decimal total = 0;
            foreach (DataRow row in lines.Rows)
            {
                if (row.RowState == DataRowState.Deleted) continue;
                if (row.IsNull("Quantity") || row.IsNull("Price")) continue;
                total += (int)row["Quantity"] * (decimal)row["Price"];
            }
            lblTotal.Text = "Итого: " + total.ToString("N2") + " руб.";
        }

        private void Save()
        {
            Validate();
            grid.EndEdit();
            BindingContext[lines].EndCurrentEdit();

            if (cbContractor.SelectedValue == null)
            {
                Warn("Выберите контрагента. Если список пуст, добавьте его в справочник «Контрагенты».");
                return;
            }

            var rows = lines.Rows.Cast<DataRow>()
                .Where(r => r.RowState != DataRowState.Deleted).ToList();
            if (rows.Count == 0)
            {
                Warn("Добавьте хотя бы одну строку с товаром.");
                return;
            }

            foreach (DataRow row in rows)
            {
                if (row.IsNull("ProductId") || row.IsNull("Quantity") || row.IsNull("Price")
                    || (int)row["Quantity"] <= 0 || (decimal)row["Price"] < 0)
                {
                    Warn("В каждой строке укажите товар, количество больше нуля и цену.");
                    return;
                }
            }

            try
            {
                using (var connection = new SqlConnection(Db.ConnectionString))
                {
                    connection.Open();
                    using (var transaction = connection.BeginTransaction())
                    {
                        var header = new SqlCommand(
                            @"INSERT INTO Documents (DocDate, DocType, ContractorId, UserName)
                              VALUES (@date, @type, @contractor, @user);
                              SELECT CAST(SCOPE_IDENTITY() AS INT);", connection, transaction);
                        header.Parameters.AddWithValue("@date", dtDate.Value.Date);
                        header.Parameters.AddWithValue("@type", docType);
                        header.Parameters.AddWithValue("@contractor", cbContractor.SelectedValue);
                        header.Parameters.AddWithValue("@user", Db.CurrentUser);
                        int documentId = (int)header.ExecuteScalar();

                        foreach (DataRow row in rows)
                        {
                            var line = new SqlCommand(
                                @"INSERT INTO DocumentLines (DocumentId, ProductId, Quantity, Price)
                                  VALUES (@document, @product, @quantity, @price)", connection, transaction);
                            line.Parameters.AddWithValue("@document", documentId);
                            line.Parameters.AddWithValue("@product", row["ProductId"]);
                            line.Parameters.AddWithValue("@quantity", row["Quantity"]);
                            line.Parameters.AddWithValue("@price", row["Price"]);
                            line.ExecuteNonQuery();
                        }

                        if (docType == "Реализация")
                        {
                            var check = new SqlCommand(
                                @"SELECT TOP 1 Name + N' (не хватает ' + CAST(-Stock AS NVARCHAR(10))
                                         + N' ' + Unit + N')'
                                  FROM vStock WHERE Stock < 0", connection, transaction);
                            object shortage = check.ExecuteScalar();
                            if (shortage != null)
                            {
                                transaction.Rollback();
                                Warn("Недостаточно товара на складе: " + shortage);
                                return;
                            }
                        }

                        transaction.Commit();
                    }
                }
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void Warn(string message)
        {
            MessageBox.Show(message, "Проверка документа", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
