using PharmacyManagement.Classes;
using System;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Shared
{
    public partial class ForgotForm : Form
    {
        public ForgotForm()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void ForgotForm_Load(object sender, EventArgs e)
        {   }

        private void btnReset_Click(object sender, EventArgs e)
        {
            string user = txtUsername.Text.Trim();
            string phone = txtPhone.Text.Trim();
            string newPass = txtNewPassword.Text;
            string confirm = txtConfirm.Text;

            if (user == "" || phone == "" || newPass == "")
            {
                MessageBox.Show("Fill in all fields.");
                return;
            }
            if (newPass.Length < 6)
            {
                MessageBox.Show("Password must be at least 6 characters.");
                return;
            }
            if (newPass != confirm)
            {
                MessageBox.Show("Passwords do not match.");
                txtConfirm.Clear();
                txtConfirm.Focus();
                return;
            }

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    int userId = 0;
                    string sql = @"SELECT u.UserID FROM Users u LEFT JOIN Staff s     ON s.UserID = u.UserID LEFT JOIN Customers c ON c.UserID = u.UserID WHERE u.Username = @u AND u.IsActive = 1 AND (s.Phone = @p OR c.Phone = @p)";
                    using (SqlCommand cmd = new SqlCommand(sql, con))
                    {
                        cmd.Parameters.AddWithValue("@u", user);
                        cmd.Parameters.AddWithValue("@p", phone);
                        object found = cmd.ExecuteScalar();
                        if (found == null)
                        {
                            MessageBox.Show("Username and phone number do not match our records.");
                            return;
                        }
                        userId = Convert.ToInt32(found);
                    }
                    using (SqlCommand upd = new SqlCommand(
                        "UPDATE Users SET PasswordHash = @h WHERE UserID = @id", con))
                    {
                        upd.Parameters.AddWithValue("@h", Security.Hash(newPass));
                        upd.Parameters.AddWithValue("@id", userId);
                        upd.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("Password changed. You can now log in.", "Success",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not reset the password.\n\n" + ex.Message);
            }
        }

        private void btnBack_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}