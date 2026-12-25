using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Admin
{
    public partial class ApprovePurchases : Form
    {
        private int selectedId = 0;
        private string selectedStatus = "";
        private bool loading = true;

        public ApprovePurchases()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void ApprovePurchases_Load(object sender, EventArgs e)
        {
            if (Session.Role != "Admin")
            {
                MessageBox.Show("Only the Admin can approve purchase requests.");
                this.Close();
                return;
            }
            if (Session.StaffID == 0)
            {
                MessageBox.Show("Your account has no staff profile, so decisions cannot be recorded.");
                this.Close();
                return;
            }

            foreach (DataGridView g in new DataGridView[] { dgvRequests, dgvLines })
            {
                g.ReadOnly = true;
                g.AllowUserToAddRows = false;
                g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                g.MultiSelect = false;
                g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            }

            txtNote.MaxLength = 300;

            cmbShow.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbShow.Items.AddRange(new object[] { "Pending", "Approved", "Rejected", "Received", "Cancelled", "All" });
            cmbShow.SelectedIndex = 0;

            loading = false;
            LoadRequests();
        }

        private void cmbShow_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!loading) LoadRequests();
        }

        private void LoadRequests()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();

                    string sql = @"SELECT p.PurchaseID AS [Req #], sp.SupplierName AS Supplier,
                                          st.FullName AS [Requested by], p.PurchaseDate AS [Date],
                                          COUNT(pi.PurchaseItemID) AS Lines,
                                          ISNULL(SUM(pi.Quantity * pi.UnitCost), 0) AS [Est. total],
                                          p.Status,
                                          ISNULL(ap.FullName, '') AS [Decided by],
                                          p.DecisionDate AS [Decided on],
                                          p.AdminNote
                                   FROM Purchases p
                                   JOIN Suppliers sp ON sp.SupplierID = p.SupplierID
                                   JOIN Staff st ON st.StaffID = p.RequestedBy
                                   LEFT JOIN Staff ap ON ap.StaffID = p.ApprovedBy
                                   LEFT JOIN PurchaseItems pi ON pi.PurchaseID = p.PurchaseID
                                   WHERE @f = 'All' OR p.Status = @f
                                   GROUP BY p.PurchaseID, sp.SupplierName, st.FullName, p.PurchaseDate,
                                            p.Status, ap.FullName, p.DecisionDate, p.AdminNote
                                   ORDER BY CASE WHEN p.Status = 'Pending' THEN 0 ELSE 1 END,
                                            CASE WHEN p.Status = 'Pending' THEN p.PurchaseID END ASC,
                                            p.PurchaseID DESC";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@f", cmbShow.Text == "" ? "Pending" : cmbShow.Text);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvRequests.DataSource = dt;

                    dgvRequests.Columns["AdminNote"].Visible = false;
                    dgvRequests.Columns["Date"].DefaultCellStyle.Format = "yyyy-MM-dd";
                    dgvRequests.Columns["Est. total"].DefaultCellStyle.Format = "N2";
                    dgvRequests.Columns["Decided on"].DefaultCellStyle.Format = "yyyy-MM-dd HH:mm";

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

                    using (SqlCommand cmd = new SqlCommand(
                        "SELECT COUNT(*) FROM Purchases WHERE Status = 'Pending'", con))
                    {
                        lblWaiting.Text = Convert.ToInt32(cmd.ExecuteScalar()) + " request(s) waiting";
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the requests.\n\n" + ex.Message +
                                "\n\nHave you run the revision 2 SQL migration?");
            }
            ClearDetails();
        }

        private void ClearDetails()
        {
            selectedId = 0;
            selectedStatus = "";
            dgvLines.DataSource = null;
            lblLinesTitle.Text = "Select a request above";
            lblTotal.Text = "";
            txtNote.Clear();
            txtNote.ReadOnly = true;
            btnApprove.Enabled = false;
            btnReject.Enabled = false;
            dgvRequests.ClearSelection();
        }
        private void dgvRequests_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            DataGridViewRow r = dgvRequests.Rows[e.RowIndex];

            selectedId = Convert.ToInt32(r.Cells["Req #"].Value);
            selectedStatus = Convert.ToString(r.Cells["Status"].Value);
            LoadLines();

            bool pending = selectedStatus == "Pending";
            btnApprove.Enabled = pending;
            btnReject.Enabled = pending;
            txtNote.ReadOnly = !pending;

            txtNote.Text = pending ? "" : Convert.ToString(r.Cells["AdminNote"].Value);
        }

        private void LoadLines()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {

                    string sql = @"SELECT m.MedicineName AS Medicine, pi.Quantity AS Qty,
                                          pi.UnitCost AS [Exp. cost],
                                          pi.Quantity * pi.UnitCost AS [Line total],
                                          lc.UnitCost AS [Last cost],
                                          ISNULL((SELECT SUM(s.Quantity) FROM Stock s
                                                  WHERE s.MedicineID = pi.MedicineID
                                                        AND s.ExpiryDate > CAST(GETDATE() AS DATE)), 0) AS [On hand]
                                   FROM PurchaseItems pi
                                   JOIN Medicines m ON m.MedicineID = pi.MedicineID
                                   OUTER APPLY (SELECT TOP 1 pi2.UnitCost
                                                FROM PurchaseItems pi2
                                                JOIN Purchases p2 ON p2.PurchaseID = pi2.PurchaseID
                                                WHERE pi2.MedicineID = pi.MedicineID
                                                      AND p2.Status = 'Received'
                                                      AND p2.PurchaseID <> pi.PurchaseID
                                                ORDER BY p2.PurchaseID DESC) lc
                                   WHERE pi.PurchaseID = @id
                                   ORDER BY m.MedicineName";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@id", selectedId);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvLines.DataSource = dt;

                    dgvLines.Columns["Exp. cost"].DefaultCellStyle.Format = "N2";
                    dgvLines.Columns["Line total"].DefaultCellStyle.Format = "N2";
                    dgvLines.Columns["Last cost"].DefaultCellStyle.Format = "N2";


                    foreach (DataGridViewRow row in dgvLines.Rows)
                    {
                        if (row.Cells["Last cost"].Value != DBNull.Value &&
                            Convert.ToDecimal(row.Cells["Exp. cost"].Value) > Convert.ToDecimal(row.Cells["Last cost"].Value))
                            row.Cells["Exp. cost"].Style.BackColor = Color.FromArgb(253, 230, 138);
                    }
                    dgvLines.ClearSelection();

                    object t = dt.Compute("SUM([Line total])", "");
                    decimal total = (t == null || t == DBNull.Value) ? 0 : Convert.ToDecimal(t);
                    lblLinesTitle.Text = "Request lines (request #" + selectedId + ")";
                    lblTotal.Text = "Estimated total: " + total.ToString("N2");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the request lines.\n\n" + ex.Message);
            }
        }
        private void btnApprove_Click(object sender, EventArgs e)
        {
            Decide("Approved");
        }

        private void btnReject_Click(object sender, EventArgs e)
        {
            Decide("Rejected");
        }

        private void Decide(string newStatus)
        {
            if (Session.Role != "Admin" || Session.StaffID == 0)
            { MessageBox.Show("Only the Admin can decide purchase requests."); return; }
            if (selectedId == 0 || selectedStatus != "Pending")
            { MessageBox.Show("Select a pending request first."); return; }

            string note = txtNote.Text.Trim();
            if (newStatus == "Rejected" && note == "")
            { MessageBox.Show("Write a short reason before rejecting."); txtNote.Focus(); return; }
            if (newStatus == "Approved" && dgvLines.Rows.Count == 0)
            { MessageBox.Show("This request has no lines, so it cannot be approved."); return; }

            string word = newStatus == "Approved" ? "approve" : "reject";
            if (MessageBox.Show("Do you want to " + word + " request #" + selectedId + "?\n" + lblTotal.Text,
                                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            int changed;
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand(
                        @"UPDATE Purchases
                          SET Status = @s, ApprovedBy = @a, DecisionDate = GETDATE(), AdminNote = @n
                          WHERE PurchaseID = @id AND Status = 'Pending'", con))
                    {
                        cmd.Parameters.AddWithValue("@s", newStatus);
                        cmd.Parameters.AddWithValue("@a", Session.StaffID);
                        cmd.Parameters.Add("@n", SqlDbType.NVarChar, 300).Value =
                            note == "" ? (object)DBNull.Value : note;
                        cmd.Parameters.AddWithValue("@id", selectedId);
                        changed = cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the decision.\n\n" + ex.Message);
                return;
            }

            if (changed == 0)
                MessageBox.Show("This request is no longer pending (it was already decided or cancelled).\nThe list will refresh.");
            else if (newStatus == "Approved")
                MessageBox.Show("Request #" + selectedId + " approved. The pharmacist can now receive the goods.");
            else
                MessageBox.Show("Request #" + selectedId + " rejected. The pharmacist will see your note.");

            LoadRequests();
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}