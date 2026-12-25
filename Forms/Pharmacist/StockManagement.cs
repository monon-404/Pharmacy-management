using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Pharmacist
{
    public partial class StockManagement : Form
    {
        private int selectedStockId = 0;
        private int selectedOldQty = 0;
        private string filter = "All";

        public StockManagement()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void StockManagement_Load(object sender, EventArgs e)
        {
            cmbMedicine.DropDownStyle = ComboBoxStyle.DropDownList;
            numQty.Minimum = 0;
            numQty.Maximum = 1000000;

            dgvStock.ReadOnly = true;
            dgvStock.AllowUserToAddRows = false;
            dgvStock.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvStock.MultiSelect = false;
            dgvStock.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            LoadMedicines();
            ClearFields();
            SetFilter("All");              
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

        private void SetFilter(string f)
        {
            filter = f;
            Button[] buttons = { btnAll, btnLow, btnExpiring, btnExpired };
            string[] keys = { "All", "Low", "Expiring", "Expired" };
            for (int i = 0; i < buttons.Length; i++)
            {
                bool on = keys[i] == f;
                buttons[i].FlatStyle = FlatStyle.Flat;
                Classes.Palette dark = Classes.Palette.Dim ? Classes.Palette.Current : null;
                buttons[i].BackColor = on ? (dark == null ? Classes.Theme.Primary : dark.Button)
                                          : (dark == null ? Classes.Theme.Soft : dark.Soft);
                buttons[i].ForeColor = on ? Color.White : (dark == null ? Classes.Theme.Ink : dark.Ink);
            }
            LoadStock();
        }

        private void btnAll_Click(object sender, EventArgs e) { SetFilter("All"); }
        private void btnLow_Click(object sender, EventArgs e) { SetFilter("Low"); }
        private void btnExpiring_Click(object sender, EventArgs e) { SetFilter("Expiring"); }
        private void btnExpired_Click(object sender, EventArgs e) { SetFilter("Expired"); }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            LoadStock();
        }

        private void LoadStock()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"
                        WITH b AS (
                            SELECT s.StockID, s.MedicineID, m.MedicineName AS Medicine, s.BatchNo AS Batch,
                                   s.Quantity AS Qty, s.ExpiryDate AS Expiry,
                                   CASE WHEN m.IsActive = 1 AND h.OnHand <= m.ReorderLevel THEN 1 ELSE 0 END AS IsLow
                            FROM Stock s
                            JOIN Medicines m ON m.MedicineID = s.MedicineID
                            CROSS APPLY (SELECT ISNULL(SUM(x.Quantity), 0) AS OnHand
                                         FROM Stock x
                                         WHERE x.MedicineID = s.MedicineID
                                               AND x.ExpiryDate > CAST(GETDATE() AS DATE)) h
                            WHERE m.MedicineName LIKE @s OR s.BatchNo LIKE @s
                        ),
                        c AS (
                            SELECT b.*,
                                   CASE WHEN b.Expiry <= CAST(GETDATE() AS DATE) THEN 'Expired'
                                        WHEN b.Expiry <= DATEADD(DAY, 30, CAST(GETDATE() AS DATE))
                                             THEN 'Expires in ' + CAST(DATEDIFF(DAY, CAST(GETDATE() AS DATE), b.Expiry) AS VARCHAR(10)) + ' d'
                                        WHEN b.IsLow = 1 THEN 'Low stock'
                                        ELSE 'OK' END AS Status
                            FROM b
                        )
                        SELECT StockID, MedicineID, IsLow, Medicine, Batch, Qty, Expiry, Status
                        FROM c
                        WHERE @f = 'All'
                           OR (@f = 'Low'      AND IsLow = 1 AND Qty > 0 AND Expiry > CAST(GETDATE() AS DATE))
                           OR (@f = 'Expiring' AND Status LIKE 'Expires%' AND Qty > 0)
                           OR (@f = 'Expired'  AND Status = 'Expired' AND Qty > 0)
                        ORDER BY Medicine, Expiry";

                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@s", "%" + txtSearch.Text.Trim() + "%");
                    da.SelectCommand.Parameters.AddWithValue("@f", filter);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvStock.DataSource = dt;

                    dgvStock.Columns["StockID"].Visible = false;
                    dgvStock.Columns["MedicineID"].Visible = false;
                    dgvStock.Columns["IsLow"].Visible = false;
                    dgvStock.Columns["Expiry"].DefaultCellStyle.Format = "yyyy-MM-dd";

                    ColourRows();
                    lblCount.Text = "Total Batches: " + dt.Rows.Count;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load stock.\n\n" + ex.Message);
            }
        }

        private void ColourRows()
        {
            foreach (DataGridViewRow row in dgvStock.Rows)
            {
                string st = Convert.ToString(row.Cells["Status"].Value);
                if (st == "Expired")
                    row.DefaultCellStyle.BackColor = Color.FromArgb(254, 202, 202);          
                else if (st.StartsWith("Expires") || st == "Low stock")
                    row.DefaultCellStyle.BackColor = Color.FromArgb(253, 230, 138);          

                if (Convert.ToInt32(row.Cells["Qty"].Value) == 0)
                    row.DefaultCellStyle.ForeColor = Color.Gray;                              
            }
            dgvStock.ClearSelection();
        }

        private void dgvStock_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            DataGridViewRow r = dgvStock.Rows[e.RowIndex];

            selectedStockId = Convert.ToInt32(r.Cells["StockID"].Value);
            selectedOldQty = Convert.ToInt32(r.Cells["Qty"].Value);

            cmbMedicine.SelectedValue = Convert.ToInt32(r.Cells["MedicineID"].Value);
            cmbMedicine.Enabled = false;
            txtBatch.Text = Convert.ToString(r.Cells["Batch"].Value);
            txtBatch.ReadOnly = true;
            numQty.Value = selectedOldQty;
            dtpExpiry.Value = Convert.ToDateTime(r.Cells["Expiry"].Value);
        }


        private void btnAdd_Click(object sender, EventArgs e)
        {
            if (selectedStockId != 0)
            { MessageBox.Show("A batch is selected. Click Clear first to add a new one."); return; }
            if (cmbMedicine.SelectedValue == null)
            { MessageBox.Show("Select a medicine."); cmbMedicine.Focus(); return; }

            string batch = txtBatch.Text.Trim();
            if (batch == "" || batch.Length > 30)
            { MessageBox.Show("Enter a batch number (up to 30 characters)."); txtBatch.Focus(); return; }
            if (numQty.Value <= 0)
            { MessageBox.Show("Quantity must be greater than 0."); numQty.Focus(); return; }
            if (dtpExpiry.Value.Date <= DateTime.Today)
            { MessageBox.Show("The expiry date must be in the future."); dtpExpiry.Focus(); return; }

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();

                    using (SqlCommand chk = new SqlCommand(
                        "SELECT COUNT(*) FROM Stock WHERE MedicineID = @m AND BatchNo = @b", con))
                    {
                        chk.Parameters.AddWithValue("@m", cmbMedicine.SelectedValue);
                        chk.Parameters.AddWithValue("@b", batch);
                        if ((int)chk.ExecuteScalar() > 0)
                        {
                            MessageBox.Show("This batch already exists for this medicine.\n" +
                                            "Select it in the grid and use Adjust to change its quantity.");
                            return;
                        }
                    }

                    using (SqlCommand cmd = new SqlCommand(
                        @"INSERT INTO Stock (MedicineID, BatchNo, Quantity, ExpiryDate)
                          VALUES (@m, @b, @q, @e)", con))
                    {
                        cmd.Parameters.AddWithValue("@m", cmbMedicine.SelectedValue);
                        cmd.Parameters.AddWithValue("@b", batch);
                        cmd.Parameters.AddWithValue("@q", (int)numQty.Value);
                        cmd.Parameters.AddWithValue("@e", dtpExpiry.Value.Date);
                        cmd.ExecuteNonQuery();
                    }
                }
                MessageBox.Show("Batch added.");
                ClearFields();
                LoadStock();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not add the batch.\n\n" + ex.Message);
            }
        }

        private void btnAdjust_Click(object sender, EventArgs e)
        {
            if (selectedStockId == 0)
            { MessageBox.Show("Select a batch from the grid first."); return; }

            int newQty = (int)numQty.Value;
            string msg = "Set quantity of batch '" + txtBatch.Text + "' from " + selectedOldQty + " to " + newQty + "?";
            if (MessageBox.Show(msg, "Confirm adjustment", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand(
                        "UPDATE Stock SET Quantity = @q, ExpiryDate = @e WHERE StockID = @id", con))
                    {
                        cmd.Parameters.AddWithValue("@q", newQty);
                        cmd.Parameters.AddWithValue("@e", dtpExpiry.Value.Date);
                        cmd.Parameters.AddWithValue("@id", selectedStockId);
                        cmd.ExecuteNonQuery();
                    }
                }
                MessageBox.Show("Batch updated.");
                ClearFields();
                LoadStock();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not update the batch.\n\n" + ex.Message);
            }
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            ClearFields();
        }

        private void ClearFields()
        {
            selectedStockId = 0;
            selectedOldQty = 0;

            cmbMedicine.Enabled = true;
            cmbMedicine.SelectedIndex = -1;
            txtBatch.ReadOnly = false;
            txtBatch.Clear();
            numQty.Value = 0;
            dtpExpiry.Value = DateTime.Today.AddYears(1);
            dgvStock.ClearSelection();
        }
    }
}