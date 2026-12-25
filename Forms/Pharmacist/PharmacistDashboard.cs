using PharmacyManagement.Classes;
using PharmacyManagement.Forms.Shared;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Pharmacist
{
    public partial class PharmacistDashboard : Form
    {
        public PharmacistDashboard()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void PharmacistDashboard_Load(object sender, EventArgs e)
        {
            this.StartPosition = FormStartPosition.CenterScreen;
            lblWelcome.Text = "Welcome, " + Session.UserName;

            dgvRequests.ReadOnly = true;
            dgvRequests.AllowUserToAddRows = false;
            dgvRequests.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvRequests.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            RefreshAll();
        }

        private void RefreshAll()
        {
            LoadCards();
            LoadRequests();
        }

        private int Count(SqlConnection con, string sql, params SqlParameter[] ps)
        {
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.AddRange(ps);
                object o = cmd.ExecuteScalar();
                return (o == null || o == DBNull.Value) ? 0 : Convert.ToInt32(o);
            }
        }

        private void LoadCards()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();

                    lblPendingRx.Text = Count(con,
                        "SELECT COUNT(*) FROM Prescriptions WHERE Status = 'Pending'").ToString();

                    lblLowStock.Text = Count(con,
                        @"SELECT COUNT(*) FROM (
                              SELECT m.MedicineID
                              FROM Medicines m
                              LEFT JOIN Stock s ON s.MedicineID = m.MedicineID
                                   AND s.ExpiryDate > CAST(GETDATE() AS DATE)
                              WHERE m.IsActive = 1
                              GROUP BY m.MedicineID, m.ReorderLevel
                              HAVING ISNULL(SUM(s.Quantity), 0) <= m.ReorderLevel
                          ) x").ToString();

                    lblExpiring.Text = Count(con,
                        @"SELECT COUNT(*) FROM Stock
                          WHERE Quantity > 0
                                AND ExpiryDate > CAST(GETDATE() AS DATE)
                                AND ExpiryDate <= DATEADD(DAY, 30, CAST(GETDATE() AS DATE))").ToString();

                    lblAwaiting.Text = Count(con,
                        "SELECT COUNT(*) FROM Purchases WHERE Status = 'Approved' AND RequestedBy = @me",
                        new SqlParameter("@me", Session.StaffID)).ToString();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the dashboard figures.\n\n" + ex.Message +
                                "\n\nHave you run the revision 2 SQL migration?");
            }
        }

        private void LoadRequests()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT p.PurchaseID AS [Req #], sp.SupplierName AS Supplier,
                                          p.PurchaseDate AS [Date],
                                          ISNULL(SUM(pi.Quantity * pi.UnitCost), 0) AS Total,
                                          p.Status, p.AdminNote AS [Admin note]
                                   FROM Purchases p
                                   JOIN Suppliers sp ON sp.SupplierID = p.SupplierID
                                   LEFT JOIN PurchaseItems pi ON pi.PurchaseID = p.PurchaseID
                                   WHERE p.RequestedBy = @me
                                   GROUP BY p.PurchaseID, sp.SupplierName, p.PurchaseDate, p.Status, p.AdminNote
                                   ORDER BY p.PurchaseID DESC";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@me", Session.StaffID);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvRequests.DataSource = dt;

                    dgvRequests.Columns["Total"].DefaultCellStyle.Format = "N2";
                    dgvRequests.Columns["Date"].DefaultCellStyle.Format = "yyyy-MM-dd";

                    foreach (DataGridViewRow row in dgvRequests.Rows)
                    {
                        switch (Convert.ToString(row.Cells["Status"].Value))
                        {
                            case "Pending": row.DefaultCellStyle.BackColor = Color.FromArgb(253, 230, 138); break;
                            case "Approved": row.DefaultCellStyle.BackColor = Color.FromArgb(187, 247, 208); break;
                            case "Received": row.DefaultCellStyle.BackColor = Color.FromArgb(187, 247, 208); break;
                            case "Rejected": row.DefaultCellStyle.BackColor = Color.FromArgb(254, 202, 202); break;
                            case "Cancelled": row.DefaultCellStyle.BackColor = Color.FromArgb(229, 231, 235); break;
                        }
                    }
                    dgvRequests.ClearSelection();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load your purchase requests.\n\n" + ex.Message);
            }
        }

        private void btnDashboard_Click(object sender, EventArgs e)
        {
            RefreshAll();
        }

        private void btnMedicines_Click(object sender, EventArgs e)
        {
            new ManageMedicines().ShowDialog();
            RefreshAll();
        }

        private void btnStock_Click(object sender, EventArgs e)
        {
            new StockManagement().ShowDialog();
            RefreshAll();
        }

        private void btnPrescriptions_Click(object sender, EventArgs e)
        {
            new PrescriptionsVerify().ShowDialog();
            RefreshAll();
        }

        private void btnRequest_Click(object sender, EventArgs e)
        {
            new PurchaseRequests().ShowDialog();
            RefreshAll();
        }

        private void btnReceive_Click(object sender, EventArgs e)
        {
            new ReceiveStock().ShowDialog();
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