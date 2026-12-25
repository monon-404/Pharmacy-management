using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;
using System.Xml.Linq;

namespace PharmacyManagement.Forms.Admin
{
    public partial class ManageCategories : Form
    {
        private int selectedId = 0;

        public ManageCategories()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void ManageCategories_Load(object sender, EventArgs e)
        {
            dgvCategories.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvCategories.MultiSelect = false;
            dgvCategories.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            LoadCategories();
            ClearFields();
        }

        private void LoadCategories()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT c.CategoryID, c.CategoryName AS [Category], c.Description, COUNT(m.MedicineID) AS [Medicines] FROM Categories c LEFT JOIN Medicines m ON m.CategoryID = c.CategoryID WHERE c.CategoryName LIKE @s GROUP BY c.CategoryID, c.CategoryName, c.Description ORDER BY c.CategoryName";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@s", "%" + txtSearch.Text.Trim() + "%");
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvCategories.DataSource = dt;
                    dgvCategories.Columns["CategoryID"].Visible = false;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load categories.\n\n" + ex.Message);
            }
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            LoadCategories();
        }

        private void dgvCategories_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            DataGridViewRow r = dgvCategories.Rows[e.RowIndex];

            selectedId = Convert.ToInt32(r.Cells["CategoryID"].Value);
            txtName.Text = r.Cells["Category"].Value.ToString();
            txtDescription.Text = r.Cells["Description"].Value.ToString();
        }

        private bool ValidateInput()
        {
            if (txtName.Text.Trim() == "")
            { MessageBox.Show("Category name is required."); txtName.Focus(); return false; }
            if (txtName.Text.Trim().Length > 50)
            { MessageBox.Show("Category name can be at most 50 characters."); txtName.Focus(); return false; }
            return true;
        }

        private object Nz(string s)
        {
            return s == "" ? (object)DBNull.Value : s;
        }

        private bool NameExists(SqlConnection con, string name, int exceptId)
        {
            using (SqlCommand cmd = new SqlCommand(
                "SELECT COUNT(*) FROM Categories WHERE CategoryName = @n AND CategoryID <> @id", con))
            {
                cmd.Parameters.AddWithValue("@n", name);
                cmd.Parameters.AddWithValue("@id", exceptId);
                return (int)cmd.ExecuteScalar() > 0;
            }
        }

        private void btnAdd_Click(object sender, EventArgs e)
        {
            if (selectedId != 0)
            { MessageBox.Show("A category is selected. Click Clear first to add a new one."); return; }
            if (!ValidateInput()) return;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    if (NameExists(con, txtName.Text.Trim(), 0))
                    { MessageBox.Show("This category already exists."); return; }

                    using (SqlCommand cmd = new SqlCommand(
                        "INSERT INTO Categories (CategoryName, Description) VALUES (@n, @d)", con))
                    {
                        cmd.Parameters.AddWithValue("@n", txtName.Text.Trim());
                        cmd.Parameters.AddWithValue("@d", Nz(txtDescription.Text.Trim()));
                        cmd.ExecuteNonQuery();
                    }
                }
                MessageBox.Show("Category added.");
                LoadCategories();
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not add the category.\n\n" + ex.Message);
            }
        }

        private void btnUpdate_Click(object sender, EventArgs e)
        {
            if (selectedId == 0)
            { MessageBox.Show("Select a category from the grid first."); return; }
            if (!ValidateInput()) return;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    if (NameExists(con, txtName.Text.Trim(), selectedId))
                    { MessageBox.Show("Another category already has this name."); return; }

                    using (SqlCommand cmd = new SqlCommand(
                        "UPDATE Categories SET CategoryName = @n, Description = @d WHERE CategoryID = @id", con))
                    {
                        cmd.Parameters.AddWithValue("@n", txtName.Text.Trim());
                        cmd.Parameters.AddWithValue("@d", Nz(txtDescription.Text.Trim()));
                        cmd.Parameters.AddWithValue("@id", selectedId);
                        cmd.ExecuteNonQuery();
                    }
                }
                MessageBox.Show("Category updated.");
                LoadCategories();
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not update the category.\n\n" + ex.Message);
            }
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (selectedId == 0)
            { MessageBox.Show("Select a category from the grid first."); return; }

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();

                    int used;
                    using (SqlCommand chk = new SqlCommand(
                        "SELECT COUNT(*) FROM Medicines WHERE CategoryID = @id", con))
                    {
                        chk.Parameters.AddWithValue("@id", selectedId);
                        used = (int)chk.ExecuteScalar();
                    }
                    if (used > 0)
                    {
                        MessageBox.Show("This category is used by " + used + " medicine(s) and cannot be deleted.\n" +
                                        "Move those medicines to another category first.",
                                        "Cannot delete", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    if (MessageBox.Show("Delete category '" + txtName.Text + "'? This cannot be undone.",
                                        "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                        return;

                    using (SqlCommand del = new SqlCommand("DELETE FROM Categories WHERE CategoryID = @id", con))
                    {
                        del.Parameters.AddWithValue("@id", selectedId);
                        del.ExecuteNonQuery();
                    }
                }
                LoadCategories();
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not delete the category.\n\n" + ex.Message);
            }
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            ClearFields();
        }

        private void ClearFields()
        {
            selectedId = 0;
            txtName.Clear();
            txtDescription.Clear();
            dgvCategories.ClearSelection();
        }
    }
}