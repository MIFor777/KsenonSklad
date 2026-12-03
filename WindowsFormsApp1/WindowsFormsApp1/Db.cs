using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Security.Cryptography;
using System.Text;

namespace KsenonSklad
{
    public static class Db
    {
        public static readonly string ConnectionString =
            ConfigurationManager.ConnectionStrings["KsenonSklad"].ConnectionString;

        public static string CurrentUser = "";
        public static string CurrentRole = "";

        public static DataTable Query(string sql, params SqlParameter[] parameters)
        {
            using (var adapter = new SqlDataAdapter(sql, ConnectionString))
            {
                adapter.SelectCommand.Parameters.AddRange(parameters);
                var table = new DataTable();
                adapter.Fill(table);
                return table;
            }
        }

        public static string Hash(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                return BitConverter.ToString(bytes).Replace("-", "");
            }
        }
    }
}