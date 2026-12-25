using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Admin
{
    public partial class ManageUsersForm : Form
    {
        private int selectedUserId = 0;
        private int selectedStaffId = 0;
        private bool selectedIsActive = true;

        public ManageUsersForm()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void ManageUsersForm_Load(object sender, EventArgs e)
        {
            cmbRole.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbRole.Items.AddRange(new object[] { "Admin", "Pharmacist", "Cashier" });
            txtPassword.UseSystemPasswordChar = true;

            dgvUsers.ReadOnly = true;
            dgvUsers.AllowUserToAddRows = false;
            dgvUsers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvUsers.MultiSelect = false;
            dgvUsers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            LoadUsers();
            ClearFields();
        }

        private void LoadUsers(string search = "")
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT u.UserID, s.StaffID, u.Username, u.Role,
                                          s.FullName, s.Phone, s.Email, s.HireDate,
                                          CASE WHEN u.IsActive = 1 THEN 'Active' ELSE 'Inactive' END AS Status
                                   FROM Users u
                                   JOIN Staff s ON s.UserID = u.UserID
                                   WHERE u.Username LIKE @s OR s.FullName LIKE @s
                                   ORDER BY u.Username";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@s", "%" + search + "%");
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvUsers.DataSource = dt;

                    dgvUsers.Columns["UserID"].Visible = false;
                    dgvUsers.Columns["StaffID"].Visible = false;
                    dgvUsers.Columns["HireDate"].DefaultCellStyle.Format = "yyyy-MM-dd";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load users.\n\n" + ex.Message);
            }
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            LoadUsers(txtSearch.Text.Trim());
        }

        private void dgvUsers_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            DataGridViewRow r = dgvUsers.Rows[e.RowIndex];

            selectedUserId = Convert.ToInt32(r.Cells["UserID"].Value);
            selectedStaffId = Convert.ToInt32(r.Cells["StaffID"].Value);
            selectedIsActive = r.Cells["Status"].Value.ToString() == "Active";

            txtUsername.Text = r.Cells["Username"].Value.ToString();
            txtUsername.ReadOnly = true;
            cmbRole.Text = r.Cells["Role"].Value.ToString();
            txtFullName.Text = r.Cells["FullName"].Value.ToString();
            txtPhone.Text = r.Cells["Phone"].Value.ToString();
            txtEmail.Text = r.Cells["Email"].Value.ToString();
            dtpHire.Value = Convert.ToDateTime(r.Cells["HireDate"].Value);
            txtPassword.Clear();

            btnToggle.Text = selectedIsActive ? "Deactivate" : "Activate";
        }

        private bool ValidateDetails()
        {
            if (txtFullName.Text.Trim() == "")
            { MessageBox.Show("Full name is required."); return false; }
            if (cmbRole.SelectedIndex < 0)
            { MessageBox.Show("Select a role."); return false; }
            if (txtPhone.Text.Trim() != "" && !Regex.IsMatch(txtPhone.Text.Trim(), @"^\d{7,15}$"))
            { MessageBox.Show("Phone must contain digits only (7 to 15 digits)."); return false; }
            if (txtEmail.Text.Trim() != "" && !Regex.IsMatch(txtEmail.Text.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            { MessageBox.Show("Enter a valid e-mail address."); return false; }
            return true;
        }

        private object Nz(string s)
        {
            return s == "" ? (object)DBNull.Value : s;
        }

        private void btnAdd_Click(object sender, EventArgs e)
        {
            if (selectedUserId != 0)
            { MessageBox.Show("A user is selected. Click Clear first to add a new one."); return; }

            string user = txtUsername.Text.Trim();
            string pass = txtPassword.Text;

            if (user.Length < 4)
            { MessageBox.Show("Username must be at least 4 characters."); return; }
            if (pass.Length < 6)
            { MessageBox.Show("Password must be at least 6 characters."); return; }
            if (!ValidateDetails()) return;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();

                    using (SqlCommand chk = new SqlCommand("SELECT COUNT(*) FROM Users WHERE Username = @u", con))
                    {
                        chk.Parameters.AddWithValue("@u", user);
                        if ((int)chk.ExecuteScalar() > 0)
                        { MessageBox.Show("That username is already taken."); return; }
                    }

                    using (SqlTransaction tx = con.BeginTransaction())
                    {
                        try
                        {
                            SqlCommand cu = new SqlCommand(
                                @"INSERT INTO Users (Username, PasswordHash, Role)
                                  OUTPUT INSERTED.UserID
                                  VALUES (@u, @p, @r)", con, tx);
                            cu.Parameters.AddWithValue("@u", user);
                            cu.Parameters.AddWithValue("@p", Security.Hash(pass));
                            cu.Parameters.AddWithValue("@r", cmbRole.Text);
                            int userId = (int)cu.ExecuteScalar();

                            SqlCommand cs = new SqlCommand(
                                @"INSERT INTO Staff (UserID, FullName, Phone, Email, HireDate)
                                  VALUES (@id, @n, @ph, @em, @hd)   ", con, tx);
                            cs.Parameters.AddWithValue("@id", userId);
                            cs.Parameters.AddWithValue("@n", txtFullName.Text.Trim());
                            cs.Parameters.AddWithValue("@ph", Nz(txtPhone.Text.Trim()));
                            cs.Parameters.AddWithValue("@em", Nz(txtEmail.Text.Trim()));
                            cs.Parameters.AddWithValue("@hd", dtpHire.Value.Date);
                            cs.ExecuteNonQuery();

                            tx.Commit();
                        }
                        catch { tx.Rollback(); throw; }
                    }
                }
                MessageBox.Show("User created.");
                LoadUsers(txtSearch.Text.Trim());
                ClearFields();
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                MessageBox.Show("That username is already taken.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not create the user.\n\n" + ex.Message);
            }
        }

        private void btnUpdate_Click(object sender, EventArgs e)
        {
            if (selectedUserId == 0)
            { MessageBox.Show("Select a user from the grid first."); return; }
            if (!ValidateDetails()) return;

            if (selectedUserId == Session.UserID && cmbRole.Text != "Admin")
            { MessageBox.Show("You cannot change your own role."); return; }

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlTransaction tx = con.BeginTransaction())
                    {
                        try
                        {
                            SqlCommand cu = new SqlCommand("UPDATE Users SET Role = @r WHERE UserID = @id", con, tx);
                            cu.Parameters.AddWithValue("@r", cmbRole.Text);
                            cu.Parameters.AddWithValue("@id", selectedUserId);
                            cu.ExecuteNonQuery();

                            SqlCommand cs = new SqlCommand(
                                @"UPDATE Staff SET FullName = @n, Phone = @ph, Email = @em, HireDate = @hd
                                  WHERE StaffID = @sid", con, tx);
                            cs.Parameters.AddWithValue("@n", txtFullName.Text.Trim());
                            cs.Parameters.AddWithValue("@ph", Nz(txtPhone.Text.Trim()));
                            cs.Parameters.AddWithValue("@em", Nz(txtEmail.Text.Trim()));
                            cs.Parameters.AddWithValue("@hd", dtpHire.Value.Date);
                            cs.Parameters.AddWithValue("@sid", selectedStaffId);
                            cs.ExecuteNonQuery();

                            tx.Commit();
                        }
                        catch { tx.Rollback(); throw; }
                    }
                }
                MessageBox.Show("User updated.");
                LoadUsers(txtSearch.Text.Trim());
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not update the user.\n\n" + ex.Message);
            }
        }

        private void btnToggle_Click(object sender, EventArgs e)
        {
            if (selectedUserId == 0)
            { MessageBox.Show("Select a user from the grid first."); return; }
            if (selectedUserId == Session.UserID)
            { MessageBox.Show("You cannot deactivate your own account."); return; }

            bool newState = !selectedIsActive;
            string word = newState ? "activate" : "deactivate";
            if (MessageBox.Show("Do you want to " + word + " '" + txtUsername.Text + "'?", "Confirm",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand("UPDATE Users SET IsActive = @a WHERE UserID = @id", con))
                    {
                        cmd.Parameters.AddWithValue("@a", newState);
                        cmd.Parameters.AddWithValue("@id", selectedUserId);
                        cmd.ExecuteNonQuery();
                    }
                }
                LoadUsers(txtSearch.Text.Trim());
                ClearFields();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not change the status.\n\n" + ex.Message);
            }
        }

        private void btnResetPass_Click(object sender, EventArgs e)
        {
            if (selectedUserId == 0)
            { MessageBox.Show("Select a user from the grid first."); return; }
            if (txtPassword.Text.Length < 6)
            { MessageBox.Show("Type the new password (at least 6 characters) in the Password box."); return; }

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand("UPDATE Users SET PasswordHash = @h WHERE UserID = @id", con))
                    {
                        cmd.Parameters.AddWithValue("@h", Security.Hash(txtPassword.Text));
                        cmd.Parameters.AddWithValue("@id", selectedUserId);
                        cmd.ExecuteNonQuery();
                    }
                }
                MessageBox.Show("Password reset for '" + txtUsername.Text + "'.");
                txtPassword.Clear();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not reset the password.\n\n" + ex.Message);
            }
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            ClearFields();
        }

        private void ClearFields()
        {
            selectedUserId = 0;
            selectedStaffId = 0;
            selectedIsActive = true;

            txtUsername.Clear();
            txtUsername.ReadOnly = false;
            txtPassword.Clear();
            txtFullName.Clear();
            txtPhone.Clear();
            txtEmail.Clear();
            dtpHire.Value = DateTime.Today;
            cmbRole.SelectedIndex = -1;
            btnToggle.Text = "Deactivate";
            dgvUsers.ClearSelection();
        }
    }
}