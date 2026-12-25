using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml.Linq;

namespace PharmacyManagement.Forms.Admin
{
    public partial class ManageSuppliers : Form
    {
        private int selectedId = 0;
        private bool selectedIsActive = true;

        public ManageSuppliers()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void ManageSuppliers_Load(object sender, EventArgs e)
        {
            dgvSuppliers.ReadOnly = true;
            dgvSuppliers.AllowUserToAddRows = false;
            dgvSuppliers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvSuppliers.MultiSelect = false;
            dgvSuppliers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            LoadSuppliers();
            ClearFields();
        }

        private void LoadSuppliers()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT SupplierID, SupplierName AS [Supplier], Phone, Email, Address,
                                          CASE WHEN IsActive = 1 THEN 'Active' ELSE 'Inactive' END AS Status
                                   FROM Suppliers
                                   WHERE (SupplierName LIKE @s OR Phone LIKE @s)
                                         AND (@all = 1 OR IsActive = 1)
                                   ORDER BY SupplierName";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@s", "%" + txtSearch.Text.Trim() + "%");
                    da.SelectCommand.Parameters.AddWithValue("@all", chkInactive.Checked ? 1 : 0);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvSuppliers.DataSource = dt;
                    dgvSuppliers.Columns["SupplierID"].Visible = false;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load suppliers.\n\n" + ex.Message);
            }
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            LoadSuppliers();
        }

        private void chkInactive_CheckedChanged(object sender, EventArgs e)
        {
            LoadSuppliers();
        }

        private void dgvSuppliers_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            DataGridViewRow r = dgvSuppliers.Rows[e.RowIndex];

            selectedId = Convert.ToInt32(r.Cells["SupplierID"].Value);
            selectedIsActive = r.Cells["Status"].Value.ToString() == "Active";

            txtName.Text = r.Cells["Supplier"].Value.ToString();
            txtPhone.Text = r.Cells["Phone"].Value.ToString();
            txtEmail.Text = r.Cells["Email"].Value.ToString();
            txtAddress.Text = r.Cells["Address"].Value.ToString();

            btnToggle.Text = selectedIsActive ? "Deactivate" : "Activate";
        }

        private bool ValidateInput()
        {
            if (txtName.Text.Trim() == "")
            { MessageBox.Show("Supplier name is required."); txtName.Focus(); return false; }
            if (txtPhone.Text.Trim() != "" && !Regex.IsMatch(txtPhone.Text.Trim(), @"^\d{7,15}$"))
            { MessageBox.Show("Phone must contain digits only (7 to 15 digits)."); txtPhone.Focus(); return false; }
            if (txtEmail.Text.Trim() != "" && !Regex.IsMatch(txtEmail.Text.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            { MessageBox.Show("Enter a valid e-mail address."); txtEmail.Focus(); return false; }
            return true;
        }

        private object Nz(string s)
        {
            return s == "" ? (object)DBNull.Value : s;
        }
        private bool NameExists(SqlConnection con, string name, int exceptId)
        {
            using (SqlCommand cmd = new SqlCommand(
                "SELECT COUNT(*) FROM Suppliers WHERE SupplierName = @n AND SupplierID <> @id", con))
            {
                cmd.Parameters.AddWithValue("@n", name);
                cmd.Parameters.AddWithValue("@id", exceptId);
                return (int)cmd.ExecuteScalar() > 0;
            }
        }

        private void btnAdd_Click(object sender, EventArgs e)
        {
            if (selectedId != 0)
            { MessageBox.Show("A supplier is selected. Click Clear first to add a new one."); return; }
            if (!ValidateInput()) return;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    if (NameExists(con, txtName.Text.Trim(), 0))
                    { MessageBox.Show("A supplier with this name already exists."); return; }

                    using (SqlCommand cmd = new SqlCommand(
                        @"INSERT INTO Suppliers (SupplierName, Phone, Email, Address)
                          VALUES (@n, @p, @e, @a)", con))
                    {
                        cmd.Parameters.AddWithValue("@n", txtName.Text.Trim());
                        cmd.Parameters.AddWithValue("@p", Nz(txtPhone.Text.Trim()));
                        cmd.Parameters.AddWithValue("@e", Nz(txtEmail.Text.Trim()));
                        cmd.Parameters.AddWithValue("@a", Nz(txtAddress.Text.Trim()));
                        cmd.ExecuteNonQuery();
                    }
                }
                MessageBox.Show("Supplier added.");
                LoadSuppliers();
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not add the supplier.\n\n" + ex.Message);
            }
        }

        private void btnUpdate_Click(object sender, EventArgs e)
        {
            if (selectedId == 0)
            { MessageBox.Show("Select a supplier from the grid first."); return; }
            if (!ValidateInput()) return;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    if (NameExists(con, txtName.Text.Trim(), selectedId))
                    { MessageBox.Show("Another supplier already has this name."); return; }

                    using (SqlCommand cmd = new SqlCommand(
                        @"UPDATE Suppliers
                          SET SupplierName = @n, Phone = @p, Email = @e, Address = @a
                          WHERE SupplierID = @id", con))
                    {
                        cmd.Parameters.AddWithValue("@n", txtName.Text.Trim());
                        cmd.Parameters.AddWithValue("@p", Nz(txtPhone.Text.Trim()));
                        cmd.Parameters.AddWithValue("@e", Nz(txtEmail.Text.Trim()));
                        cmd.Parameters.AddWithValue("@a", Nz(txtAddress.Text.Trim()));
                        cmd.Parameters.AddWithValue("@id", selectedId);
                        cmd.ExecuteNonQuery();
                    }
                }
                MessageBox.Show("Supplier updated.");
                LoadSuppliers();
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not update the supplier.\n\n" + ex.Message);
            }

        }

        private void btnToggle_Click(object sender, EventArgs e)
        {
            if (selectedId == 0)
            { MessageBox.Show("Select a supplier from the grid first."); return; }

            bool newState = !selectedIsActive;
            string word = newState ? "activate" : "deactivate";
            if (MessageBox.Show("Do you want to " + word + " '" + txtName.Text + "'?", "Confirm",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand(
                        "UPDATE Suppliers SET IsActive = @a WHERE SupplierID = @id", con))
                    {
                        cmd.Parameters.AddWithValue("@a", newState);
                        cmd.Parameters.AddWithValue("@id", selectedId);
                        cmd.ExecuteNonQuery();
                    }
                }
                LoadSuppliers();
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
            txtName.Clear();
            txtPhone.Clear();
            txtEmail.Clear();
            txtAddress.Clear();
            btnToggle.Text = "Deactivate";
            dgvSuppliers.ClearSelection();
        }
    }
}