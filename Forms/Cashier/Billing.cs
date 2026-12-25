using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Cashier
{
    public partial class Billing : Form
    {
        private const int RxValidDays = 30;

        private DataTable cart = new DataTable();
        private bool loading = true;

        public Billing()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void Billing_Load(object sender, EventArgs e)
        {
            this.StartPosition = FormStartPosition.CenterScreen;

            if (Session.Role != "Cashier" || Session.StaffID == 0)
            {
                MessageBox.Show("Only a cashier with a staff profile can make sales.");
                this.Close();
                return;
            }

            cart.Columns.Add("MedicineID", typeof(int));
            cart.Columns.Add("Medicine", typeof(string));
            cart.Columns.Add("Qty", typeof(int));
            cart.Columns.Add("UnitPrice", typeof(decimal));
            cart.Columns.Add("Subtotal", typeof(decimal), "Qty * UnitPrice");
            cart.Columns.Add("Rx", typeof(bool));
            dgvCart.DataSource = cart;
            dgvCart.Columns["MedicineID"].Visible = false;
            dgvCart.Columns["Rx"].Visible = false;
            dgvCart.Columns["UnitPrice"].DefaultCellStyle.Format = "N2";
            dgvCart.Columns["Subtotal"].DefaultCellStyle.Format = "N2";

            foreach (DataGridView g in new DataGridView[] { dgvMedicines, dgvCart })
            {
                g.ReadOnly = true;
                g.AllowUserToAddRows = false;
                g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                g.MultiSelect = false;
                g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            }

            cmbCustomer.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbPrescription.DropDownStyle = ComboBoxStyle.DropDownList;
            numQty.Minimum = 1;
            numQty.Maximum = 10000;
            numQty.Value = 1;

            lblCashier.Text = "Cashier: " + GetMyName();

            LoadCustomers();
            LoadPrescriptions();
            LoadMedicines();
            UpdateTotal();

            this.FormClosing += Billing_FormClosing;
            loading = false;
        }

        private void Billing_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (cart.Rows.Count > 0 &&
                MessageBox.Show("This bill has not been saved. Close and discard it?", "Unsaved bill",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                e.Cancel = true;
        }

        private string GetMyName()
        {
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

        private int SelectedCustomerId()
        {
            return cmbCustomer.SelectedValue is int ? (int)cmbCustomer.SelectedValue : 0;
        }

        private int? SelectedPrescriptionId()
        {
            if (cmbPrescription.SelectedValue is int) return (int)cmbPrescription.SelectedValue;
            return null;
        }

        private void LoadCustomers()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    DataTable dt = new DataTable();
                    new SqlDataAdapter(
                        @"SELECT 0 AS CustomerID, 'Walk-in customer' AS Display, 0 AS SortKey
                          UNION ALL
                          SELECT CustomerID, FullName + ISNULL(' (' + Phone + ')', ''), 1 FROM Customers
                          ORDER BY SortKey, Display", con).Fill(dt);
                    cmbCustomer.DataSource = dt;
                    cmbCustomer.DisplayMember = "Display";
                    cmbCustomer.ValueMember = "CustomerID";
                    cmbCustomer.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load customers.\n\n" + ex.Message);
            }
        }

        private void cmbCustomer_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!loading) LoadPrescriptions();
        }

        private void LoadPrescriptions()
        {
            cmbPrescription.DataSource = null;
            cmbPrescription.Items.Clear();

            int cid = SelectedCustomerId();
            if (cid == 0) { cmbPrescription.Enabled = false; return; }
            cmbPrescription.Enabled = true;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT PrescriptionID,
                                          'Rx #' + CAST(PrescriptionID AS VARCHAR(10)) + ' - ' + DoctorName +
                                          ' (' + CONVERT(VARCHAR(10), IssueDate, 23) + ')' AS Display
                                   FROM Prescriptions
                                   WHERE CustomerID = @c AND Status = 'Verified'
                                         AND (@days = 0 OR IssueDate >= DATEADD(DAY, -@days, CAST(GETDATE() AS DATE)))
                                   ORDER BY IssueDate DESC";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@c", cid);
                    da.SelectCommand.Parameters.AddWithValue("@days", RxValidDays);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    cmbPrescription.DataSource = dt;
                    cmbPrescription.DisplayMember = "Display";
                    cmbPrescription.ValueMember = "PrescriptionID";
                    cmbPrescription.SelectedIndex = -1;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load prescriptions.\n\n" + ex.Message);
            }
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            LoadMedicines();
        }

        private void LoadMedicines()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT TOP 200 m.MedicineID, m.MedicineName AS Medicine, m.GenericName AS Generic,
                                          m.Price,
                                          CASE WHEN m.RequiresPrescription = 1 THEN 'Yes' ELSE 'No' END AS Rx,
                                          ISNULL((SELECT SUM(s.Quantity) FROM Stock s
                                                  WHERE s.MedicineID = m.MedicineID
                                                        AND s.ExpiryDate > CAST(GETDATE() AS DATE)), 0) AS [In stock]
                                   FROM Medicines m
                                   WHERE m.IsActive = 1 AND (m.MedicineName LIKE @s OR m.GenericName LIKE @s)
                                   ORDER BY m.MedicineName";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@s", "%" + txtSearch.Text.Trim() + "%");
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvMedicines.DataSource = dt;

                    dgvMedicines.Columns["MedicineID"].Visible = false;
                    dgvMedicines.Columns["Price"].DefaultCellStyle.Format = "N2";

                    foreach (DataGridViewRow row in dgvMedicines.Rows)
                    {
                        if (Convert.ToInt32(row.Cells["In stock"].Value) == 0)
                            row.DefaultCellStyle.ForeColor = Color.Gray;
                        else if (Convert.ToString(row.Cells["Rx"].Value) == "Yes")
                            row.DefaultCellStyle.BackColor = Color.FromArgb(237, 233, 254);
                    }
                    dgvMedicines.ClearSelection();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load medicines.\n\n" + ex.Message);
            }
        }

        private void dgvMedicines_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0) btnAdd_Click(sender, e);
        }

        private void btnAdd_Click(object sender, EventArgs e)
        {
            if (dgvMedicines.SelectedRows.Count == 0)
            { MessageBox.Show("Click a medicine in the list first."); return; }

            DataGridViewRow sel = dgvMedicines.SelectedRows[0];
            int medId = Convert.ToInt32(sel.Cells["MedicineID"].Value);
            string name = Convert.ToString(sel.Cells["Medicine"].Value);
            int qty = (int)numQty.Value;

            decimal price = 0;
            bool needsRx = false, active = false;
            int available = 0;
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand(
                        @"SELECT m.Price, m.RequiresPrescription, m.IsActive,
                                 ISNULL((SELECT SUM(s.Quantity) FROM Stock s
                                         WHERE s.MedicineID = m.MedicineID
                                               AND s.ExpiryDate > CAST(GETDATE() AS DATE)), 0)
                          FROM Medicines m WHERE m.MedicineID = @m", con))
                    {
                        cmd.Parameters.AddWithValue("@m", medId);
                        using (SqlDataReader rd = cmd.ExecuteReader())
                        {
                            if (rd.Read())
                            {
                                price = rd.GetDecimal(0);
                                needsRx = rd.GetBoolean(1);
                                active = rd.GetBoolean(2);
                                available = Convert.ToInt32(rd.GetValue(3));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not check the medicine.\n\n" + ex.Message);
                return;
            }

            if (!active)
            { MessageBox.Show(name + " is no longer on sale."); LoadMedicines(); return; }

            if (needsRx && SelectedPrescriptionId() == null)
            {
                MessageBox.Show(SelectedCustomerId() == 0
                    ? name + " needs a prescription.\nSelect the registered customer first, then choose their verified prescription."
                    : name + " needs a verified prescription.\nChoose one in the Prescription box (the customer may have none yet).");
                return;
            }

            DataRow[] found = cart.Select("MedicineID = " + medId);
            DataRow existing = found.Length > 0 ? found[0] : null;
            int already = existing == null ? 0 : (int)existing["Qty"];

            if (qty + already > available)
            {
                int left = Math.Max(0, available - already);
                MessageBox.Show(left == 0
                    ? "No sellable stock left for " + name + "."
                    : "Only " + left + " unit(s) of " + name + " can still be added.");
                return;
            }

            if (existing != null)
            {
                existing["Qty"] = already + qty;
            }
            else
            {
                DataRow nr = cart.NewRow();
                nr["MedicineID"] = medId;
                nr["Medicine"] = name;
                nr["Qty"] = qty;
                nr["UnitPrice"] = price;
                nr["Rx"] = needsRx;
                cart.Rows.Add(nr);
            }

            numQty.Value = 1;
            UpdateTotal();
            txtSearch.Focus();
        }

        private void btnRemove_Click(object sender, EventArgs e)
        {
            if (dgvCart.CurrentRow == null || dgvCart.CurrentRow.DataBoundItem == null)
            { MessageBox.Show("Select a line to remove."); return; }

            DataRow r = ((DataRowView)dgvCart.CurrentRow.DataBoundItem).Row;
            cart.Rows.Remove(r);
            UpdateTotal();
        }

        private void UpdateTotal()
        {
            object t = cart.Compute("SUM(Subtotal)", "");
            decimal total = (t == null || t == DBNull.Value) ? 0 : Convert.ToDecimal(t);
            lblTotal.Text = total.ToString("N2");
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            if (cart.Rows.Count > 0 &&
                MessageBox.Show("Discard this bill?", "Confirm", MessageBoxButtons.YesNo,
                                MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            ResetBill();
        }

        private void ResetBill()
        {
            cart.Clear();
            numQty.Value = 1;
            txtSearch.Clear();
            cmbCustomer.SelectedIndex = 0;
            LoadPrescriptions();
            UpdateTotal();
        }

        private void btnProceed_Click(object sender, EventArgs e)
        {
            if (cart.Rows.Count == 0)
            { MessageBox.Show("The bill is empty."); return; }

            int cid = SelectedCustomerId();
            int? rxId = SelectedPrescriptionId();
            bool hasRx = cart.Select("Rx = true").Length > 0;

            if (hasRx && rxId == null)
            {
                MessageBox.Show("The bill contains prescription-only medicine.\nSelect a customer and their verified prescription, " +
                                "or remove those items.");
                return;
            }

            if (MessageBox.Show("Save this bill and take payment?\nTotal: " + lblTotal.Text, "Confirm",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            int saleId;
            try
            {
                saleId = SaveSale(cid == 0 ? (int?)null : cid, hasRx ? rxId : null);
            }
            catch (Exception ex)
            {
                MessageBox.Show("The bill could not be saved. Nothing was changed.\n\n" + ex.Message);
                LoadMedicines();
                return;
            }

            bool paid;
            using (Payment pay = new Payment(saleId))
            {
                pay.ShowDialog(this);
                paid = pay.Paid;
            }
            if (!paid)
                MessageBox.Show("Sale #" + saleId + " was saved without payment.\n" +
                                "It shows as Unpaid on your dashboard, where you can double-click it to take payment.");

            ResetBill();
            LoadMedicines();
        }

        private int SaveSale(int? customerId, int? prescriptionId)
        {
            using (SqlConnection con = DB.Connect())
            {
                con.Open();
                using (SqlTransaction tx = con.BeginTransaction())
                {
                    try
                    {
                        if (prescriptionId != null)
                        {
                            SqlCommand chk = new SqlCommand(
                                @"SELECT COUNT(*) FROM Prescriptions
                                  WHERE PrescriptionID = @p AND CustomerID = @c AND Status = 'Verified'", con, tx);
                            chk.Parameters.AddWithValue("@p", prescriptionId.Value);
                            chk.Parameters.AddWithValue("@c", customerId.HasValue ? (object)customerId.Value : DBNull.Value);
                            if ((int)chk.ExecuteScalar() == 0)
                                throw new Exception("The selected prescription is no longer verified for this customer.");
                        }

                        SqlCommand h = new SqlCommand(
                            @"INSERT INTO Sales (CustomerID, StaffID, PrescriptionID)
                              OUTPUT INSERTED.SaleID VALUES (@c, @s, @p)", con, tx);
                        h.Parameters.AddWithValue("@c", customerId.HasValue ? (object)customerId.Value : DBNull.Value);
                        h.Parameters.AddWithValue("@s", Session.StaffID);
                        h.Parameters.AddWithValue("@p", prescriptionId.HasValue ? (object)prescriptionId.Value : DBNull.Value);
                        int saleId = (int)h.ExecuteScalar();

                        foreach (DataRow row in cart.Rows)
                        {
                            int medId = (int)row["MedicineID"];
                            int qty = (int)row["Qty"];

                            SqlCommand li = new SqlCommand(
                                @"INSERT INTO SalesItems (SaleID, MedicineID, Quantity, UnitPrice)
                                  VALUES (@sa, @m, @q, @u)", con, tx);
                            li.Parameters.AddWithValue("@sa", saleId);
                            li.Parameters.AddWithValue("@m", medId);
                            li.Parameters.AddWithValue("@q", qty);
                            li.Parameters.AddWithValue("@u", (decimal)row["UnitPrice"]);
                            li.ExecuteNonQuery();

                            SqlCommand sel = new SqlCommand(
                                @"SELECT StockID, Quantity FROM Stock WITH (UPDLOCK)
                                  WHERE MedicineID = @m AND Quantity > 0
                                        AND ExpiryDate > CAST(GETDATE() AS DATE)
                                  ORDER BY ExpiryDate", con, tx);
                            sel.Parameters.AddWithValue("@m", medId);
                            DataTable batches = new DataTable();
                            new SqlDataAdapter(sel).Fill(batches);

                            int remaining = qty;
                            foreach (DataRow b in batches.Rows)
                            {
                                if (remaining == 0) break;
                                int take = Math.Min(remaining, (int)b["Quantity"]);
                                SqlCommand up = new SqlCommand(
                                    "UPDATE Stock SET Quantity = Quantity - @t WHERE StockID = @id", con, tx);
                                up.Parameters.AddWithValue("@t", take);
                                up.Parameters.AddWithValue("@id", (int)b["StockID"]);
                                up.ExecuteNonQuery();
                                remaining -= take;
                            }
                            if (remaining > 0)
                                throw new Exception("Not enough stock for " + row["Medicine"] + " (someone else may have just sold it).");
                        }

                        tx.Commit();
                        return saleId;
                    }
                    catch { tx.Rollback(); throw; }
                }
            }
        }
    }
}