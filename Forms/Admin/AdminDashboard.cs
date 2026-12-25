using PharmacyManagement.Classes;
using PharmacyManagement.Forms.Shared;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Admin
{
    public partial class AdminDashboard : Form
    {
        public AdminDashboard()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void AdminDashboard_Load(object sender, EventArgs e)
        {
            lblWelcome.Text = "Welcome, " + Session.UserName;

            dgvRecent.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvRecent.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            LoadCards();
            LoadRecentSales();
        }
        private void LoadCards()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    object sales = Scalar(con,
                        @"SELECT ISNULL(SUM(si.Quantity * si.UnitPrice), 0)
                          FROM Sales s JOIN SalesItems si ON si.SaleID = s.SaleID
                          WHERE CAST(s.SalesDate AS DATE) = CAST(GETDATE() AS DATE)");
                    lblSales.Text = Convert.ToDecimal(sales).ToString("N2");

                    object low = Scalar(con,
                        @"SELECT COUNT(*) FROM (
                              SELECT m.MedicineID
                              FROM Medicines m
                              LEFT JOIN Stock s ON s.MedicineID = m.MedicineID
                                   AND s.ExpiryDate > CAST(GETDATE() AS DATE)
                              WHERE m.IsActive = 1
                              GROUP BY m.MedicineID, m.ReorderLevel
                              HAVING ISNULL(SUM(s.Quantity), 0) <= m.ReorderLevel
                          ) x");
                    lblLowStock.Text = low.ToString();

                    object users = Scalar(con, "SELECT COUNT(*) FROM Users WHERE IsActive = 1");
                    lblUsers.Text = users.ToString();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load dashboard figures.\n\n" + ex.Message);
            }
        }

        private object Scalar(SqlConnection con, string sql)
        {
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                return cmd.ExecuteScalar();
            }
        }

        private void LoadRecentSales()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT TOP 10 s.SaleID AS [Sale #],
                                          s.SalesDate AS [Date / time],
                                          st.FullName AS Cashier,
                                          ISNULL(SUM(si.Quantity * si.UnitPrice), 0) AS Total
                                   FROM Sales s
                                   JOIN Staff st ON st.StaffID = s.StaffID
                                   LEFT JOIN SalesItems si ON si.SaleID = s.SaleID
                                   GROUP BY s.SaleID, s.SalesDate, st.FullName
                                   ORDER BY s.SalesDate DESC;";
                    DataTable dt = new DataTable();
                    new SqlDataAdapter(sql, con).Fill(dt);
                    dgvRecent.DataSource = dt;
                    if (dgvRecent.Columns.Contains("Total"))
                        dgvRecent.Columns["Total"].DefaultCellStyle.Format = "N2";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load recent sales.\n\n" + ex.Message);
            }
        }

        private void btnDashboard_Click(object sender, EventArgs e)
        {
            RefreshAll();
        }
        private void btnUsers_Click(object sender, EventArgs e)
        {
             new ManageUsersForm().ShowDialog();
        }

        private void btnSuppliers_Click(object sender, EventArgs e)
        {
             new ManageSuppliers().ShowDialog();
        }

        private void btnCategories_Click(object sender, EventArgs e)
        {
             new ManageCategories().ShowDialog();
        }
        private void btnApprovePurchases_Click(object sender, EventArgs e)
        {
             new ApprovePurchases().ShowDialog();
        }
        private void btnReports_Click(object sender, EventArgs e)
        {
             new Reports().ShowDialog();
        }

        private void btnChangePass_Click(object sender, EventArgs e)
        {
             new ChangePassword().ShowDialog();
        }

        private void btnLogout_Click(object sender, EventArgs e)
        {
            this.Close();
        }
        private void RefreshAll()
        {
            LoadCards();
            LoadRecentSales();
        }

        private void panel1_Paint(object sender, PaintEventArgs e)
        {

        }

        private void panel4_Paint(object sender, PaintEventArgs e)
        {

        }

        private void panel5_Paint(object sender, PaintEventArgs e)
        {

        }
    }
}