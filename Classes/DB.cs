using System;
using System.Data;
using System.Data.SqlClient;

namespace PharmacyManagement
{
    public static class DB
    {
        private static readonly string connectionString = @"Data Source=localhost;Initial Catalog=pharmacy_9rt;Persist Security Info=True;Integrated Security=True;Encrypt=True;TrustServerCertificate=True";

        public static SqlConnection Connect()
        {
            SqlConnection con = new SqlConnection(connectionString);
            return con;
        }

        public static SqlParameter P(string name, object value)
        {
            return new SqlParameter(name, value ?? DBNull.Value);
        }

        public static DataTable GetTable(string sql, SqlParameter[] ps)
        {
            using (SqlConnection con = Connect())
            {
                con.Open();
                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    if (ps != null)
                    {
                        cmd.Parameters.AddRange(ps);
                    }
                    using (SqlDataAdapter adapter = new SqlDataAdapter(cmd))
                    {
                        DataTable dt = new DataTable();
                        adapter.Fill(dt);
                        return dt;
                    }
                }
            }
        }
    }
}
