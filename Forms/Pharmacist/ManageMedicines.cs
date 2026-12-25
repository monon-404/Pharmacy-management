using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;
using System.Xml.Linq;

namespace PharmacyManagement.Forms.Pharmacist
{
    public partial class ManageMedicines : Form
    {
        private int selectedId = 0;
        private bool selectedIsActive = true;
        private int selectedOnHand = 0;

        public ManageMedicines()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void ManageMedicines_Load(object sender, EventArgs e)
        {
            cmbCategory.DropDownStyle = ComboBoxStyle.DropDownList;
            numReorder.Minimum = 0;
            numReorder.Maximum = 100000;
            numReorder.Value = 10;

            dgvMedicines.ReadOnly = true;
            dgvMedicines.AllowUserToAddRows = false;
            dgvMedicines.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvMedicines.MultiSelect = false;
            dgvMedicines.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            LoadCategories();
            LoadMedicines();
            ClearFields();
        }

        private void LoadCategories()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    DataTable dt = new DataTable();
                    new SqlDataAdapter("SELECT CategoryID, CategoryName FROM Categories ORDER BY CategoryName", con).Fill(dt);
                    cmbCategory.DataSource = dt;
                    cmbCategory.DisplayMember = "CategoryName";  
                    cmbCategory.ValueMember = "CategoryID";       
                    cmbCategory.SelectedIndex = -1;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load categories.\n\n" + ex.Message);
            }
        }

        private void LoadMedicines()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT m.MedicineID, m.CategoryID,
                                          m.MedicineName AS [Medicine], m.GenericName AS [Generic],
                                          c.CategoryName AS [Category], m.Price,
                                          CASE WHEN m.RequiresPrescription = 1 THEN 'Yes' ELSE 'No' END AS [Rx],
                                          m.ReorderLevel AS [Reorder],
                                          ISNULL((SELECT SUM(s.Quantity) FROM Stock s
                                                  WHERE s.MedicineID = m.MedicineID
                                                        AND s.ExpiryDate > CAST(GETDATE() AS DATE)), 0) AS [On hand],
                                          CASE WHEN m.IsActive = 1 THEN 'Active' ELSE 'Inactive' END AS Status
                                   FROM Medicines m
                                   JOIN Categories c ON c.CategoryID = m.CategoryID
                                   WHERE (m.MedicineName LIKE @s OR m.GenericName LIKE @s)
                                         AND (@all = 1 OR m.IsActive = 1)
                                   ORDER BY m.MedicineName";

                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@s", "%" + txtSearch.Text.Trim() + "%");
                    da.SelectCommand.Parameters.AddWithValue("@all", chkInactive.Checked ? 1 : 0);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvMedicines.DataSource = dt;

                    dgvMedicines.Columns["MedicineID"].Visible = false;
                    dgvMedicines.Columns["CategoryID"].Visible = false;
                    dgvMedicines.Columns["Price"].DefaultCellStyle.Format = "N2";

                    foreach (DataGridViewRow row in dgvMedicines.Rows)
                    {
                        if (Convert.ToString(row.Cells["Status"].Value) == "Inactive")
                        {
                            row.DefaultCellStyle.ForeColor = Color.Gray;
                            row.DefaultCellStyle.BackColor = Color.FromArgb(229, 231, 235);
                        }
                        else if (Convert.ToInt32(row.Cells["On hand"].Value) <= Convert.ToInt32(row.Cells["Reorder"].Value))
                        {
                            row.DefaultCellStyle.BackColor = Color.FromArgb(253, 230, 138);
                        }
                    }
                    dgvMedicines.ClearSelection();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load medicines.\n\n" + ex.Message);
            }
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            LoadMedicines();
        }

        private void chkInactive_CheckedChanged(object sender, EventArgs e)
        {
            LoadMedicines();
        }

        private void dgvMedicines_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            DataGridViewRow r = dgvMedicines.Rows[e.RowIndex];

            selectedId = Convert.ToInt32(r.Cells["MedicineID"].Value);
            selectedIsActive = Convert.ToString(r.Cells["Status"].Value) == "Active";
            selectedOnHand = Convert.ToInt32(r.Cells["On hand"].Value);

            txtName.Text = Convert.ToString(r.Cells["Medicine"].Value);
            txtGeneric.Text = Convert.ToString(r.Cells["Generic"].Value);
            cmbCategory.SelectedValue = Convert.ToInt32(r.Cells["CategoryID"].Value);
            txtPrice.Text = Convert.ToDecimal(r.Cells["Price"].Value).ToString("0.00");
            numReorder.Value = Convert.ToInt32(r.Cells["Reorder"].Value);
            chkRx.Checked = Convert.ToString(r.Cells["Rx"].Value) == "Yes";

            btnToggle.Text = selectedIsActive ? "Deactivate" : "Activate";
        }

        private bool ValidateInput(out decimal price)
        {
            price = 0;
            if (txtName.Text.Trim() == "")
            { MessageBox.Show("Medicine name is required."); txtName.Focus(); return false; }
            if (cmbCategory.SelectedValue == null)
            { MessageBox.Show("Select a category."); cmbCategory.Focus(); return false; }
            if (!decimal.TryParse(txtPrice.Text.Trim(), out price) || price < 0 || price > 99999999)
            { MessageBox.Show("Enter a valid price (0 or more)."); txtPrice.Focus(); return false; }
            return true;
        }

        private object Nz(string s)
        {
            return s == "" ? (object)DBNull.Value : s;
        }

        private bool NameExists(SqlConnection con, string name, int exceptId)
        {
            using (SqlCommand cmd = new SqlCommand(
                "SELECT COUNT(*) FROM Medicines WHERE MedicineName = @n AND MedicineID <> @id", con))
            {
                cmd.Parameters.AddWithValue("@n", name);
                cmd.Parameters.AddWithValue("@id", exceptId);
                return (int)cmd.ExecuteScalar() > 0;
            }
        }

        private void btnAdd_Click(object sender, EventArgs e)
        {
            if (selectedId != 0)
            { MessageBox.Show("A medicine is selected. Click Clear first to add a new one."); return; }

            decimal price;
            if (!ValidateInput(out price)) return;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    if (NameExists(con, txtName.Text.Trim(), 0))
                    { MessageBox.Show("A medicine with this name already exists."); return; }

                    using (SqlCommand cmd = new SqlCommand(
                        @"INSERT INTO Medicines (CategoryID, MedicineName, GenericName, Price, RequiresPrescription, ReorderLevel)
                          VALUES (@c, @n, @g, @p, @rx, @r)", con))
                    {
                        cmd.Parameters.AddWithValue("@c", cmbCategory.SelectedValue);
                        cmd.Parameters.AddWithValue("@n", txtName.Text.Trim());
                        cmd.Parameters.AddWithValue("@g", Nz(txtGeneric.Text.Trim()));
                        cmd.Parameters.AddWithValue("@p", price);
                        cmd.Parameters.AddWithValue("@rx", chkRx.Checked);
                        cmd.Parameters.AddWithValue("@r", (int)numReorder.Value);
                        cmd.ExecuteNonQuery();
                    }
                }
                MessageBox.Show("Medicine added.");
                LoadMedicines();
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not add the medicine.\n\n" + ex.Message);
            }
        }

        private void btnUpdate_Click(object sender, EventArgs e)
        {
            if (selectedId == 0)
            { MessageBox.Show("Select a medicine from the grid first."); return; }

            decimal price;
            if (!ValidateInput(out price)) return;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    if (NameExists(con, txtName.Text.Trim(), selectedId))
                    { MessageBox.Show("Another medicine already has this name."); return; }

                    using (SqlCommand cmd = new SqlCommand(
                        @"UPDATE Medicines
                          SET CategoryID = @c, MedicineName = @n, GenericName = @g, Price = @p,
                              RequiresPrescription = @rx, ReorderLevel = @r
                          WHERE MedicineID = @id", con))
                    {
                        cmd.Parameters.AddWithValue("@c", cmbCategory.SelectedValue);
                        cmd.Parameters.AddWithValue("@n", txtName.Text.Trim());
                        cmd.Parameters.AddWithValue("@g", Nz(txtGeneric.Text.Trim()));
                        cmd.Parameters.AddWithValue("@p", price);
                        cmd.Parameters.AddWithValue("@rx", chkRx.Checked);
                        cmd.Parameters.AddWithValue("@r", (int)numReorder.Value);
                        cmd.Parameters.AddWithValue("@id", selectedId);
                        cmd.ExecuteNonQuery();
                    }
                }
                MessageBox.Show("Medicine updated.");
                LoadMedicines();
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not update the medicine.\n\n" + ex.Message);
            }
        }

        private void btnToggle_Click(object sender, EventArgs e)
        {
            if (selectedId == 0)
            { MessageBox.Show("Select a medicine from the grid first."); return; }

            bool newState = !selectedIsActive;
            string msg = "Do you want to " + (newState ? "activate" : "deactivate") + " '" + txtName.Text + "'?";
            if (!newState && selectedOnHand > 0)
                msg += "\n\nIt still has " + selectedOnHand + " unit(s) in stock. The stock stays in the database, " +
                       "but the medicine cannot be sold while it is inactive.";

            if (MessageBox.Show(msg, "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand(
                        "UPDATE Medicines SET IsActive = @a WHERE MedicineID = @id", con))
                    {
                        cmd.Parameters.AddWithValue("@a", newState);
                        cmd.Parameters.AddWithValue("@id", selectedId);
                        cmd.ExecuteNonQuery();
                    }
                }
                LoadMedicines();
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not change the status.\n\n" + ex.Message);
            }
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            ClearFields();
        }

        private void ClearFields()
        {
            selectedId = 0;
            selectedIsActive = true;
            selectedOnHand = 0;

            txtName.Clear();
            txtGeneric.Clear();
            txtPrice.Clear();
            numReorder.Value = 10;
            chkRx.Checked = false;
            cmbCategory.SelectedIndex = -1;
            btnToggle.Text = "Deactivate";
            dgvMedicines.ClearSelection();
        }
    }
}