using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Pharmacist
{
    public partial class PurchaseRequests : Form
    {
        private DataTable lines = new DataTable(); 
        private int selectedRequestId = 0;
        private string selectedRequestStatus = "";
        private bool loading = true;

        public PurchaseRequests()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void PurchaseRequests_Load(object sender, EventArgs e)
        {
            if (Session.Role != "Pharmacist" || Session.StaffID == 0)
            {
                MessageBox.Show("Only a pharmacist can raise purchase requests.");
                this.Close();
                return;
            }
            lines.Columns.Add("MedicineID", typeof(int));
            lines.Columns.Add("Medicine", typeof(string));
            lines.Columns.Add("Qty", typeof(int));
            lines.Columns.Add("UnitCost", typeof(decimal));
            lines.Columns.Add("LineTotal", typeof(decimal), "Qty * UnitCost");
            dgvLines.DataSource = lines;
            dgvLines.Columns["MedicineID"].Visible = false;
            dgvLines.Columns["UnitCost"].DefaultCellStyle.Format = "N2";
            dgvLines.Columns["LineTotal"].DefaultCellStyle.Format = "N2";

            foreach (DataGridView g in new DataGridView[] { dgvLines, dgvMyRequests })
            {
                g.ReadOnly = true;
                g.AllowUserToAddRows = false;
                g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                g.MultiSelect = false;
                g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            }

            cmbSupplier.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbMedicine.DropDownStyle = ComboBoxStyle.DropDownList;
            numQty.Minimum = 1;
            numQty.Maximum = 100000;
            numQty.Value = 1;

            lblRequestDate.Text = DateTime.Today.ToString("yyyy-MM-dd");
            lblRequestedBy.Text = GetMyName();

            LoadSuppliers();
            LoadMedicines();
            LoadMyRequests();
            UpdateTotal();
            btnCancelRequest.Enabled = false;

            this.FormClosing += (s, a) =>
            {
                if (lines.Rows.Count > 0 &&
                    MessageBox.Show("You have an unsaved request. Close and discard it?", "Unsaved request",
                                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    a.Cancel = true;
            };

            loading = false;
        }

        private string GetMyName()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand("SELECT FullName FROM Staff WHERE StaffID = @id", con))
                    {
                        cmd.Parameters.AddWithValue("@id", Session.StaffID);
                        object o = cmd.ExecuteScalar();
                        return o == null ? Session.UserName : o.ToString();
                    }
                }
            }
            catch { return Session.UserName; }
        }

        private void LoadSuppliers()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    DataTable dt = new DataTable();
                    new SqlDataAdapter(
                        "SELECT SupplierID, SupplierName FROM Suppliers WHERE IsActive = 1 ORDER BY SupplierName", con).Fill(dt);
                    cmbSupplier.DataSource = dt;
                    cmbSupplier.DisplayMember = "SupplierName";
                    cmbSupplier.ValueMember = "SupplierID";
                    cmbSupplier.SelectedIndex = -1;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load suppliers.\n\n" + ex.Message);
            }
        }

        private void LoadMedicines()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    DataTable dt = new DataTable();
                    new SqlDataAdapter(
                        "SELECT MedicineID, MedicineName FROM Medicines WHERE IsActive = 1 ORDER BY MedicineName", con).Fill(dt);
                    cmbMedicine.DataSource = dt;
                    cmbMedicine.DisplayMember = "MedicineName";
                    cmbMedicine.ValueMember = "MedicineID";
                    cmbMedicine.SelectedIndex = -1;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load medicines.\n\n" + ex.Message);
            }
        }

        private void cmbMedicine_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loading || cmbMedicine.SelectedIndex < 0 || !(cmbMedicine.SelectedValue is int)) return;
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand(
                        @"SELECT TOP 1 pi.UnitCost
                          FROM PurchaseItems pi JOIN Purchases p ON p.PurchaseID = pi.PurchaseID
                          WHERE pi.MedicineID = @m AND p.Status IN ('Approved', 'Received')
                          ORDER BY p.PurchaseID DESC", con))
                    {
                        cmd.Parameters.AddWithValue("@m", (int)cmbMedicine.SelectedValue);
                        object o = cmd.ExecuteScalar();
                        if (o != null && o != DBNull.Value)
                            txtCost.Text = Convert.ToDecimal(o).ToString("0.00");
                    }
                }
            }
            catch {}
        }

        private void btnAddLine_Click(object sender, EventArgs e)
        {
            if (cmbMedicine.SelectedIndex < 0 || !(cmbMedicine.SelectedValue is int))
            { MessageBox.Show("Select a medicine."); cmbMedicine.Focus(); return; }

            decimal cost;
            if (!decimal.TryParse(txtCost.Text.Trim(), out cost) || cost <= 0 || cost > 99999999)
            { MessageBox.Show("Enter a valid expected unit cost (greater than 0)."); txtCost.Focus(); return; }

            int medId = (int)cmbMedicine.SelectedValue;
            foreach (DataRow r in lines.Rows)
            {
                if ((int)r["MedicineID"] == medId)
                {
                    MessageBox.Show("This medicine is already in the request.\nRemove its line first if you want to change it.");
                    return;
                }
            }

            lines.Rows.Add(medId, cmbMedicine.Text, (int)numQty.Value, cost);

            cmbMedicine.SelectedIndex = -1;
            numQty.Value = 1;
            txtCost.Clear();
            cmbSupplier.Enabled = false;
            UpdateTotal();
            cmbMedicine.Focus();
        }

        private void btnRemove_Click(object sender, EventArgs e)
        {
            if (dgvLines.CurrentRow == null)
            { MessageBox.Show("Select a line to remove."); return; }

            lines.Rows.RemoveAt(dgvLines.CurrentRow.Index);
            if (lines.Rows.Count == 0) cmbSupplier.Enabled = true;
            UpdateTotal();
        }

        private void UpdateTotal()
        {
            object t = lines.Compute("SUM(LineTotal)", "");
            decimal total = (t == null || t == DBNull.Value) ? 0 : Convert.ToDecimal(t);
            lblTotal.Text = "Estimated total: " + total.ToString("N2");
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            if (lines.Rows.Count > 0 &&
                MessageBox.Show("Clear the current request?", "Confirm",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            ResetForm();
        }

        private void ResetForm()
        {
            lines.Clear();
            cmbSupplier.Enabled = true;
            cmbSupplier.SelectedIndex = -1;
            cmbMedicine.SelectedIndex = -1;
            numQty.Value = 1;
            txtCost.Clear();
            UpdateTotal();
        }

        private void btnSubmit_Click(object sender, EventArgs e)
        {
            if (cmbSupplier.SelectedValue == null)
            { MessageBox.Show("Select a supplier."); cmbSupplier.Focus(); return; }
            if (lines.Rows.Count == 0)
            { MessageBox.Show("Add at least one medicine to the request."); return; }

            if (MessageBox.Show("Submit this request (" + lines.Rows.Count + " line(s), " +
                                lblTotal.Text.ToLower() + ") to the Admin for approval?",
                                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                int id = SubmitRequest(Convert.ToInt32(cmbSupplier.SelectedValue), lines);
                ResetForm();
                LoadMyRequests();
                MessageBox.Show("Request #" + id + " submitted. It is now waiting for the Admin's approval.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not submit the request.\n\n" + ex.Message);
            }
        }

        private int SubmitRequest(int supplierId, DataTable requestLines)
        {
            using (SqlConnection con = DB.Connect())
            {
                con.Open();
                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        SqlCommand h = new SqlCommand(
                            @"INSERT INTO Purchases (SupplierID, RequestedBy)
                              OUTPUT INSERTED.PurchaseID VALUES (@s, @r)", con, tx);
                        h.Parameters.AddWithValue("@s", supplierId);
                        h.Parameters.AddWithValue("@r", Session.StaffID);
                        int purchaseId = (int)h.ExecuteScalar();

                        foreach (DataRow row in requestLines.Rows)
                        {
                            SqlCommand li = new SqlCommand(
                                @"INSERT INTO PurchaseItems (PurchaseID, MedicineID, Quantity, UnitCost)
                                  VALUES (@p, @m, @q, @c)", con, tx);
                            li.Parameters.AddWithValue("@p", purchaseId);
                            li.Parameters.AddWithValue("@m", (int)row["MedicineID"]);
                            li.Parameters.AddWithValue("@q", (int)row["Qty"]);
                            li.Parameters.AddWithValue("@c", (decimal)row["UnitCost"]);
                            li.ExecuteNonQuery();
                        }
                        tx.Commit();
                        return purchaseId;
                    }
                    catch { tx.Rollback(); throw; }
                }
            }
        }

        private void LoadMyRequests()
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
                    dgvMyRequests.DataSource = dt;

                    dgvMyRequests.Columns["Total"].DefaultCellStyle.Format = "N2";
                    dgvMyRequests.Columns["Date"].DefaultCellStyle.Format = "yyyy-MM-dd";

                    foreach (DataGridViewRow row in dgvMyRequests.Rows)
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
                    dgvMyRequests.ClearSelection();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load your requests.\n\n" + ex.Message +
                                "\n\nHave you run the revision 2 SQL migration?");
            }
            selectedRequestId = 0;
            selectedRequestStatus = "";
            btnCancelRequest.Enabled = false;
        }

        private void dgvMyRequests_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            DataGridViewRow r = dgvMyRequests.Rows[e.RowIndex];
            selectedRequestId = Convert.ToInt32(r.Cells["Req #"].Value);
            selectedRequestStatus = Convert.ToString(r.Cells["Status"].Value);
            btnCancelRequest.Enabled = selectedRequestStatus == "Pending";
        }

        private void dgvMyRequests_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            int id = Convert.ToInt32(dgvMyRequests.Rows[e.RowIndex].Cells["Req #"].Value);
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    SqlDataAdapter da = new SqlDataAdapter(
                        @"SELECT m.MedicineName, pi.Quantity, pi.UnitCost
                          FROM PurchaseItems pi JOIN Medicines m ON m.MedicineID = pi.MedicineID
                          WHERE pi.PurchaseID = @id ORDER BY m.MedicineName", con);
                    da.SelectCommand.Parameters.AddWithValue("@id", id);
                    DataTable dt = new DataTable();
                    da.Fill(dt);

                    StringBuilder sb = new StringBuilder();
                    foreach (DataRow r in dt.Rows)
                        sb.AppendLine(r["MedicineName"] + "   x " + r["Quantity"] + "   @ " +
                                      Convert.ToDecimal(r["UnitCost"]).ToString("N2"));
                    MessageBox.Show(sb.ToString(), "Request #" + id);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the request lines.\n\n" + ex.Message);
            }
        }

        private void btnCancelRequest_Click(object sender, EventArgs e)
        {
            if (selectedRequestId == 0 || selectedRequestStatus != "Pending")
            { MessageBox.Show("Select one of your pending requests first."); return; }

            if (MessageBox.Show("Cancel request #" + selectedRequestId + "?", "Confirm",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            int changed;
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand(
                        @"UPDATE Purchases SET Status = 'Cancelled'
                          WHERE PurchaseID = @id AND RequestedBy = @me AND Status = 'Pending'", con))
                    {
                        cmd.Parameters.AddWithValue("@id", selectedRequestId);
                        cmd.Parameters.AddWithValue("@me", Session.StaffID);
                        changed = cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not cancel the request.\n\n" + ex.Message);
                return;
            }

            if (changed == 0)
                MessageBox.Show("This request is no longer pending (the Admin may have just decided it).");
            else
                MessageBox.Show("Request cancelled.");

            LoadMyRequests();
        }
    }
}