using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Pharmacist
{
    public partial class ReceiveStock : Form
    {
        private DataTable lines = new DataTable();
        private int selectedId = 0;

        public ReceiveStock()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void ReceiveStock_Load(object sender, EventArgs e)
        {
            if (Session.Role != "Pharmacist" || Session.StaffID == 0)
            {
                MessageBox.Show("Only a pharmacist can receive stock.");
                this.Close();
                return;
            }

            dgvRequests.ReadOnly = true;
            dgvRequests.AllowUserToAddRows = false;
            dgvRequests.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvRequests.MultiSelect = false;
            dgvRequests.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            lines.Columns.Add("MedicineID", typeof(int));
            lines.Columns.Add("Medicine", typeof(string));
            lines.Columns.Add("Qty", typeof(int));
            lines.Columns.Add("Batch", typeof(string));
            lines.Columns.Add("Expiry", typeof(string));
            dgvLines.DataSource = lines;

            dgvLines.AllowUserToAddRows = false;
            dgvLines.AllowUserToDeleteRows = false;
            dgvLines.SelectionMode = DataGridViewSelectionMode.CellSelect;
            dgvLines.EditMode = DataGridViewEditMode.EditOnEnter;
            dgvLines.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvLines.Columns["MedicineID"].Visible = false;
            dgvLines.Columns["Medicine"].ReadOnly = true;
            dgvLines.Columns["Qty"].ReadOnly = true;
            dgvLines.Columns["Batch"].HeaderText = "Batch no.";
            dgvLines.Columns["Expiry"].HeaderText = "Expiry date (yyyy-mm-dd)";

            lblLinesTitle.Text = "Select an approved request above";
            btnReceive.Enabled = false;

            LoadApproved();
        }

        private void LoadApproved()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT p.PurchaseID AS [Req #], sp.SupplierName AS Supplier,
                                          p.DecisionDate AS [Approved on],
                                          ISNULL(ap.FullName, '') AS [Approved by],
                                          ISNULL(p.AdminNote, '') AS [Admin note],
                                          ISNULL(SUM(pi.Quantity * pi.UnitCost), 0) AS [Est. total]
                                   FROM Purchases p
                                   JOIN Suppliers sp ON sp.SupplierID = p.SupplierID
                                   LEFT JOIN Staff ap ON ap.StaffID = p.ApprovedBy
                                   LEFT JOIN PurchaseItems pi ON pi.PurchaseID = p.PurchaseID
                                   WHERE p.Status = 'Approved' AND p.RequestedBy = @me
                                   GROUP BY p.PurchaseID, sp.SupplierName, p.DecisionDate, ap.FullName, p.AdminNote
                                   ORDER BY p.DecisionDate, p.PurchaseID";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@me", Session.StaffID);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvRequests.DataSource = dt;

                    dgvRequests.Columns["Approved on"].DefaultCellStyle.Format = "yyyy-MM-dd";
                    dgvRequests.Columns["Est. total"].DefaultCellStyle.Format = "N2";
                    dgvRequests.ClearSelection();
                    lblCount.Text = dt.Rows.Count + " approved request(s) waiting";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load approved requests.\n\n" + ex.Message +
                                "\n\nHave you run the revision 2 SQL migration?");
            }

            selectedId = 0;
            lines.Clear();
            lblLinesTitle.Text = "Select an approved request above";
            btnReceive.Enabled = false;
        }

        private void dgvRequests_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            selectedId = Convert.ToInt32(dgvRequests.Rows[e.RowIndex].Cells["Req #"].Value);
            LoadLines();
        }

        private void LoadLines()
        {
            lines.Clear();
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    DataTable dt = new DataTable();
                    SqlDataAdapter da = new SqlDataAdapter(
                        @"SELECT pi.MedicineID, m.MedicineName, pi.Quantity
                          FROM PurchaseItems pi JOIN Medicines m ON m.MedicineID = pi.MedicineID
                          WHERE pi.PurchaseID = @id ORDER BY m.MedicineName", con);
                    da.SelectCommand.Parameters.AddWithValue("@id", selectedId);
                    da.Fill(dt);

                    foreach (DataRow r in dt.Rows)
                        lines.Rows.Add((int)r["MedicineID"], r["MedicineName"].ToString(), (int)r["Quantity"], "", "");
                }
                lblLinesTitle.Text = "Enter batch details from the delivery note (request #" + selectedId + ")";
                btnReceive.Enabled = lines.Rows.Count > 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the request lines.\n\n" + ex.Message);
            }
        }

        private void dgvLines_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            string col = dgvLines.Columns[e.ColumnIndex].Name;
            if (col == "Batch" || col == "Expiry")
            {
                e.CellStyle.BackColor = string.IsNullOrWhiteSpace(Convert.ToString(e.Value))
                    ? Color.FromArgb(254, 202, 202)
                    : Color.FromArgb(219, 234, 254);
            }
        }

        private void btnReceive_Click(object sender, EventArgs e)
        {
            if (selectedId == 0 || lines.Rows.Count == 0)
            { MessageBox.Show("Select an approved request first."); return; }

            dgvLines.EndEdit();
            ((CurrencyManager)this.BindingContext[lines]).EndCurrentEdit();

            for (int i = 0; i < lines.Rows.Count; i++)
            {
                DataRow r = lines.Rows[i];
                string batch = Convert.ToString(r["Batch"]).Trim();
                DateTime exp;

                if (batch == "" || batch.Length > 30)
                {
                    MessageBox.Show("Enter a batch number (up to 30 characters) for " + r["Medicine"] + ".");
                    dgvLines.CurrentCell = dgvLines.Rows[i].Cells["Batch"];
                    return;
                }
                if (!DateTime.TryParse(Convert.ToString(r["Expiry"]), out exp))
                {
                    MessageBox.Show("Enter a valid expiry date for " + r["Medicine"] + " (for example 2028-06-30).");
                    dgvLines.CurrentCell = dgvLines.Rows[i].Cells["Expiry"];
                    return;
                }
                if (exp.Date <= DateTime.Today)
                {
                    MessageBox.Show("The expiry date for " + r["Medicine"] + " must be in the future.");
                    dgvLines.CurrentCell = dgvLines.Rows[i].Cells["Expiry"];
                    return;
                }
            }

            if (MessageBox.Show("Receive " + lines.Rows.Count + " line(s) into stock for request #" + selectedId + "?",
                                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            using (SqlConnection con = DB.Connect())
            {
                con.Open();
                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        SqlCommand up = new SqlCommand(
                            @"UPDATE Purchases
                              SET Status = 'Received', ReceivedDate = CAST(GETDATE() AS DATE)
                              WHERE PurchaseID = @id AND Status = 'Approved' AND RequestedBy = @me", con, tx);
                        up.Parameters.AddWithValue("@id", selectedId);
                        up.Parameters.AddWithValue("@me", Session.StaffID);
                        if (up.ExecuteNonQuery() == 0)
                            throw new Exception("This request is not in the Approved state any more.");

                        foreach (DataRow r in lines.Rows)
                        {
                            int medId = (int)r["MedicineID"];
                            string batch = Convert.ToString(r["Batch"]).Trim();
                            int qty = (int)r["Qty"];
                            DateTime exp = DateTime.Parse(Convert.ToString(r["Expiry"])).Date;

                            SqlCommand chk = new SqlCommand(
                                "SELECT ExpiryDate FROM Stock WHERE MedicineID = @m AND BatchNo = @b", con, tx);
                            chk.Parameters.AddWithValue("@m", medId);
                            chk.Parameters.AddWithValue("@b", batch);
                            object existing = chk.ExecuteScalar();
                            if (existing != null && Convert.ToDateTime(existing).Date != exp)
                                throw new Exception("Batch " + batch + " of " + r["Medicine"] +
                                    " already exists with expiry " + Convert.ToDateTime(existing).ToString("yyyy-MM-dd") +
                                    ". Use the same expiry date, or a different batch number.");

                            SqlCommand st = new SqlCommand(
                                @"UPDATE Stock SET Quantity = Quantity + @q
                                  WHERE MedicineID = @m AND BatchNo = @b;
                                  IF @@ROWCOUNT = 0
                                      INSERT INTO Stock (MedicineID, BatchNo, Quantity, ExpiryDate)
                                      VALUES (@m, @b, @q, @e);", con, tx);
                            st.Parameters.AddWithValue("@m", medId);
                            st.Parameters.AddWithValue("@b", batch);
                            st.Parameters.AddWithValue("@q", qty);
                            st.Parameters.AddWithValue("@e", exp);
                            st.ExecuteNonQuery();
                        }
                        tx.Commit();
                    }
                    catch (Exception ex)
                    {
                        tx.Rollback();
                        MessageBox.Show("Could not receive the stock. Nothing was saved.\n\n" + ex.Message);
                        return;
                    }
                }
            }

            MessageBox.Show("Stock received. Request #" + selectedId + " is now marked as Received.");
            LoadApproved();
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}