using PharmacyManagement.Classes;
using PharmacyManagement.Forms.Shared;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Cashier
{
    public partial class CashierDashboard : Form
    {
        public CashierDashboard()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void CashierDashboard_Load(object sender, EventArgs e)
        {
            dgvRecent.ReadOnly = true;
            dgvRecent.AllowUserToAddRows = false;
            dgvRecent.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvRecent.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            if (Session.StaffID == 0)
            {
                MessageBox.Show("Your account has no staff profile, so you cannot make sales.\nAsk the Admin to check your account.");
                btnNewBill.Enabled = false;
            }

            lblWelcome.Text = "Welcome, " + GetMyName();
            RefreshAll();
        }

        private string GetMyName()
        {
            if (Session.StaffID == 0) return Session.UserName;
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand("SELECT FullName FROM Staff WHERE StaffID = @s", con))
                    {
                        cmd.Parameters.AddWithValue("@s", Session.StaffID);
                        object o = cmd.ExecuteScalar();
                        return o == null ? Session.UserName : o.ToString();
                    }
                }
            }
            catch { return Session.UserName; }
        }

        private void RefreshAll()
        {
            LoadCards();
            LoadRecentSales();
        }

        private object Scalar(SqlConnection con, string sql)
        {
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.AddWithValue("@me", Session.StaffID);
                return cmd.ExecuteScalar();
            }
        }

        private void LoadCards()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();

                    lblSalesToday.Text = Convert.ToInt32(Scalar(con,
                        @"SELECT COUNT(*) FROM Sales
                          WHERE StaffID = @me AND CAST(SalesDate AS DATE) = CAST(GETDATE() AS DATE)")).ToString();

                    lblRevenue.Text = Convert.ToDecimal(Scalar(con,
                        @"SELECT ISNULL(SUM(si.Quantity * si.UnitPrice), 0)
                          FROM Sales s JOIN SalesItems si ON si.SaleID = s.SaleID
                          WHERE s.StaffID = @me AND CAST(s.SalesDate AS DATE) = CAST(GETDATE() AS DATE)")).ToString("N2");

                    int unpaid = Convert.ToInt32(Scalar(con,
                        @"SELECT COUNT(*) FROM Sales s
                          WHERE s.StaffID = @me
                                AND NOT EXISTS (SELECT 1 FROM Payments p WHERE p.SaleID = s.SaleID)"));
                    lblUnpaid.Text = unpaid.ToString();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the dashboard figures.\n\n" + ex.Message);
            }
        }

        private void LoadRecentSales()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT TOP 5 s.SaleID AS [Sale #], s.SalesDate AS [Date / time],
                                          ISNULL(c.FullName, 'Walk-in') AS Customer,
                                          ISNULL(SUM(si.Quantity * si.UnitPrice), 0) AS Total,
                                          CASE WHEN EXISTS (SELECT 1 FROM Payments p WHERE p.SaleID = s.SaleID)
                                               THEN 'Paid' ELSE 'Unpaid' END AS Status
                                   FROM Sales s
                                   LEFT JOIN Customers c ON c.CustomerID = s.CustomerID
                                   LEFT JOIN SalesItems si ON si.SaleID = s.SaleID
                                   WHERE s.StaffID = @me
                                   GROUP BY s.SaleID, s.SalesDate, c.FullName
                                   ORDER BY s.SalesDate DESC, s.SaleID DESC";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@me", Session.StaffID);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvRecent.DataSource = dt;

                    dgvRecent.Columns["Date / time"].DefaultCellStyle.Format = "yyyy-MM-dd HH:mm";
                    dgvRecent.Columns["Total"].DefaultCellStyle.Format = "N2";

                    foreach (DataGridViewRow row in dgvRecent.Rows)
                    {
                        if (Convert.ToString(row.Cells["Status"].Value) == "Unpaid")
                            row.DefaultCellStyle.BackColor = Color.FromArgb(253, 230, 138);
                    }
                    dgvRecent.ClearSelection();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load your recent sales.\n\n" + ex.Message);
            }
        }
        private void btnDashboard_Click(object sender, EventArgs e)
        {
            RefreshAll();
        }

        private void btnNewBill_Click(object sender, EventArgs e)
        {
            new Billing().ShowDialog();
            RefreshAll();
        }

        private void btnChangePass_Click(object sender, EventArgs e)
        {
            new ChangePassword().ShowDialog();
        }

        private void btnLogout_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}