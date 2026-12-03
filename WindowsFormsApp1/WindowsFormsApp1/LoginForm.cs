using System;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace KsenonSklad
{
    public class LoginForm : Form
    {
        private readonly TextBox txtLogin = new TextBox { Left = 110, Top = 20, Width = 180 };
        private readonly TextBox txtPassword = new TextBox
        {
            Left = 110,
            Top = 55,
            Width = 180,
            UseSystemPasswordChar = true
        };

        public LoginForm()
        {
            Text = "Вход в систему «Складской учёт»";
            ClientSize = new Size(320, 140);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            var btnLogin = new Button { Text = "Войти", Left = 110, Top = 95, Width = 85, Height = 28 };
            var btnExit = new Button { Text = "Выход", Left = 205, Top = 95, Width = 85, Height = 28 };
            btnLogin.Click += Login;
            btnExit.Click += (s, e) => Close();
            AcceptButton = btnLogin;

            Controls.AddRange(new Control[]
            {
                new Label { Text = "Логин:", Left = 20, Top = 23, AutoSize = true },
                new Label { Text = "Пароль:", Left = 20, Top = 58, AutoSize = true },
                txtLogin, txtPassword, btnLogin, btnExit
            });
        }

        private void Login(object sender, EventArgs e)
        {
            try
            {
                var table = Db.Query(
                    "SELECT FullName, Role FROM Users WHERE Login = @login AND PasswordHash = @hash",
                    new SqlParameter("@login", txtLogin.Text.Trim()),
                    new SqlParameter("@hash", Db.Hash(txtPassword.Text)));

                if (table.Rows.Count == 0)
                {
                    MessageBox.Show("Неверный логин или пароль.", "Вход",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                Db.CurrentUser = table.Rows[0]["FullName"].ToString();
                Db.CurrentRole = table.Rows[0]["Role"].ToString();
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось подключиться к базе данных:\n" + ex.Message, "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}