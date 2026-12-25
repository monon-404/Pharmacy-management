using PharmacyManagement.Classes;
using PharmacyManagement.Forms.Shared;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Customer
{
    public partial class CustomerDashboard : Form
    {
        public CustomerDashboard()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void CustomerDashboard_Load(object sender, EventArgs e)
        {
            dgvRecent.ReadOnly = true;
            dgvRecent.AllowUserToAddRows = false;
            dgvRecent.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvRecent.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            if (Session.CustomerID == 0)
            {
                MessageBox.Show("Your account has no customer profile yet, so orders and prescriptions are unavailable.\n" +
                                "Please ask the pharmacy staff to check your account.");
                btnOrders.Enabled = false;
                btnUpload.Enabled = false;
            }

            lblWelcome.Text = "Welcome, " + GetMyName();
            RefreshAll();
        }

        private string GetMyName()
        {
            if (Session.CustomerID == 0) return Session.UserName;
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand(
                        "SELECT FullName FROM Customers WHERE CustomerID = @c", con))
                    {
                        cmd.Parameters.AddWithValue("@c", Session.CustomerID);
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
            LoadRecentOrders();
        }

        private int Count(SqlConnection con, string sql)
        {
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.AddWithValue("@c", Session.CustomerID);
                object o = cmd.ExecuteScalar();
                return (o == null || o == DBNull.Value) ? 0 : Convert.ToInt32(o);
            }
        }

        private void LoadCards()
        {
            if (Session.CustomerID == 0)
            {
                lblOrders.Text = lblPendingRx.Text = lblVerifiedRx.Text = "0";
                return;
            }
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    lblOrders.Text = Count(con, "SELECT COUNT(*) FROM Sales WHERE CustomerID = @c").ToString();
                    lblPendingRx.Text = Count(con,
                        "SELECT COUNT(*) FROM Prescriptions WHERE CustomerID = @c AND Status = 'Pending'").ToString();
                    lblVerifiedRx.Text = Count(con,
                        "SELECT COUNT(*) FROM Prescriptions WHERE CustomerID = @c AND Status = 'Verified'").ToString();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load your figures.\n\n" + ex.Message);
            }
        }
        private void LoadRecentOrders()
        {
            if (Session.CustomerID == 0) { dgvRecent.DataSource = null; return; }
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT TOP 5 s.SaleID AS [Order #], s.SalesDate AS [Date],
                                          ISNULL(SUM(si.Quantity), 0) AS Items,
                                          ISNULL(SUM(si.Quantity * si.UnitPrice), 0) AS Total
                                   FROM Sales s
                                   LEFT JOIN SalesItems si ON si.SaleID = s.SaleID
                                   WHERE s.CustomerID = @c
                                   GROUP BY s.SaleID, s.SalesDate
                                   ORDER BY s.SalesDate DESC, s.SaleID DESC";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@c", Session.CustomerID);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvRecent.DataSource = dt;
                    dgvRecent.Columns["Date"].DefaultCellStyle.Format = "yyyy-MM-dd HH:mm";
                    dgvRecent.Columns["Total"].DefaultCellStyle.Format = "N2";
                    dgvRecent.ClearSelection();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load your recent orders.\n\n" + ex.Message);
            }
        }

        private void btnDashboard_Click(object sender, EventArgs e)
        {
            RefreshAll();
        }

        private void btnBrowse_Click(object sender, EventArgs e)
        {
            new BrowseMedicines().ShowDialog();
        }

        private void btnOrders_Click(object sender, EventArgs e)
        {
            new MyOrders().ShowDialog();
            RefreshAll();
        }

        private void btnUpload_Click(object sender, EventArgs e)
        {
            new UploadPrescription().ShowDialog();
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