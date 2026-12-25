using PharmacyManagement.Classes;
using PharmacyManagement.Forms.Cashier;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Customer
{
    public partial class MyOrders : Form
    {
        private int selectedSaleId = 0;

        public MyOrders()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void MyOrders_Load(object sender, EventArgs e)
        {
            if (Session.CustomerID == 0)
            {
                MessageBox.Show("Your account has no customer profile, so there are no orders to show.");
                this.Close();
                return;
            }

            foreach (DataGridView g in new DataGridView[] { dgvOrders, dgvItems })
            {
                g.ReadOnly = true;
                g.AllowUserToAddRows = false;
                g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                g.MultiSelect = false;
                g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            }

            btnReceipt.Enabled = false;
            LoadOrders();
        }

        private void LoadOrders()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT s.SaleID AS [Order #], s.SalesDate AS [Date],
                                          ISNULL(SUM(si.Quantity), 0) AS Items,
                                          ISNULL(SUM(si.Quantity * si.UnitPrice), 0) AS Total,
                                          CASE WHEN EXISTS (SELECT 1 FROM Payments p WHERE p.SaleID = s.SaleID)
                                               THEN 'Paid' ELSE 'Unpaid' END AS Status
                                   FROM Sales s
                                   LEFT JOIN SalesItems si ON si.SaleID = s.SaleID
                                   WHERE s.CustomerID = @c
                                   GROUP BY s.SaleID, s.SalesDate
                                   ORDER BY s.SalesDate DESC, s.SaleID DESC";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@c", Session.CustomerID);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvOrders.DataSource = dt;

                    dgvOrders.Columns["Date"].DefaultCellStyle.Format = "yyyy-MM-dd HH:mm";
                    dgvOrders.Columns["Total"].DefaultCellStyle.Format = "N2";

                    foreach (DataGridViewRow row in dgvOrders.Rows)
                    {
                        if (Convert.ToString(row.Cells["Status"].Value) == "Unpaid")
                            row.DefaultCellStyle.BackColor = Color.FromArgb(253, 230, 138);
                    }

                    object spent = dt.Compute("SUM(Total)", "");
                    object unpaid = dt.Compute("SUM(Total)", "Status = 'Unpaid'");
                    decimal totalSpent = (spent == null || spent == DBNull.Value) ? 0 : Convert.ToDecimal(spent);
                    decimal totalUnpaid = (unpaid == null || unpaid == DBNull.Value) ? 0 : Convert.ToDecimal(unpaid);

                    lblSummary.Text = dt.Rows.Count + " order(s), total " + totalSpent.ToString("N2") +
                                      (totalUnpaid > 0 ? "  (unpaid: " + totalUnpaid.ToString("N2") + ")" : "");

                    dgvOrders.ClearSelection();
                    if (dt.Rows.Count > 0)
                    {
                        dgvOrders.Rows[0].Selected = true;
                        ShowOrder(Convert.ToInt32(dt.Rows[0]["Order #"]));
                    }
                    else
                    {
                        lblInfo.Text = "You have no orders yet.";
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load your orders.\n\n" + ex.Message);
            }
        }

        private void dgvOrders_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            ShowOrder(Convert.ToInt32(dgvOrders.Rows[e.RowIndex].Cells["Order #"].Value));
        }

        private void ShowOrder(int saleId)
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();

                    using (SqlCommand cmd = new SqlCommand(
                        @"SELECT s.SalesDate, st.FullName,
                                 ISNULL((SELECT TOP 1 p.Method FROM Payments p WHERE p.SaleID = s.SaleID ORDER BY p.PaymentID), ''),
                                 ISNULL(rx.DoctorName, '')
                          FROM Sales s
                          JOIN Staff st ON st.StaffID = s.StaffID
                          LEFT JOIN Prescriptions rx ON rx.PrescriptionID = s.PrescriptionID
                          WHERE s.SaleID = @id AND s.CustomerID = @c", con))
                    {
                        cmd.Parameters.AddWithValue("@id", saleId);
                        cmd.Parameters.AddWithValue("@c", Session.CustomerID);
                        using (SqlDataReader rd = cmd.ExecuteReader())
                        {
                            if (!rd.Read()) return;
                            string method = rd.GetString(2);
                            string doctor = rd.GetString(3);
                            lblInfo.Text = "Order #" + saleId + "  |  " + rd.GetDateTime(0).ToString("yyyy-MM-dd HH:mm") +
                                           "  |  Served by " + rd.GetString(1) +
                                           "  |  " + (method == "" ? "Not paid yet" : "Paid by " + method) +
                                           (doctor == "" ? "" : "  |  Prescription from " + doctor);
                        }
                    }

                    SqlDataAdapter da = new SqlDataAdapter(
                        @"SELECT m.MedicineName AS Medicine, si.Quantity AS Qty, si.UnitPrice AS Price,
                                 si.Quantity * si.UnitPrice AS Total
                          FROM SalesItems si JOIN Medicines m ON m.MedicineID = si.MedicineID
                          WHERE si.SaleID = @id ORDER BY m.MedicineName", con);
                    da.SelectCommand.Parameters.AddWithValue("@id", saleId);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvItems.DataSource = dt;
                    dgvItems.Columns["Price"].DefaultCellStyle.Format = "N2";
                    dgvItems.Columns["Total"].DefaultCellStyle.Format = "N2";
                    dgvItems.ClearSelection();

                    selectedSaleId = saleId;
                    btnReceipt.Enabled = true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the order details.\n\n" + ex.Message);
            }
        }

        private void btnReceipt_Click(object sender, EventArgs e)
        {
            if (selectedSaleId == 0) return;
            new Invoice(selectedSaleId).ShowDialog();
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}