using PharmacyManagement.Classes;
using System;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Shared
{
    public partial class ChangePassword : Form
    {
        public ChangePassword()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void ChangePassword_Load(object sender, EventArgs e)
        {
            this.StartPosition = FormStartPosition.CenterScreen;
            txtOld.UseSystemPasswordChar = true;
            txtNew.UseSystemPasswordChar = true;
            txtConfirm.UseSystemPasswordChar = true;
            this.AcceptButton = btnChange;
            this.CancelButton = btnCancel;
        }

        private void chkShow_CheckedChanged(object sender, EventArgs e)
        {
            bool hide = !chkShow.Checked;
            txtOld.UseSystemPasswordChar = hide;
            txtNew.UseSystemPasswordChar = hide;
            txtConfirm.UseSystemPasswordChar = hide;
        }

        private void btnChange_Click(object sender, EventArgs e)
        {
            string oldPass = txtOld.Text;
            string newPass = txtNew.Text;
            string confirm = txtConfirm.Text;

            if (oldPass == "" || newPass == "" || confirm == "")
            {
                MessageBox.Show("Fill in all three fields.");
                return;
            }
            if (newPass.Length < 6)
            {
                MessageBox.Show("New password must be at least 6 characters.");
                txtNew.Focus();
                return;
            }
            if (newPass != confirm)
            {
                MessageBox.Show("New password and confirmation do not match.");
                txtConfirm.Clear();
                txtConfirm.Focus();
                return;
            }
            if (newPass == oldPass)
            {
                MessageBox.Show("The new password must be different from the current one.");
                txtNew.Focus();
                return;
            }

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();

                    using (SqlCommand chk = new SqlCommand(
                        "SELECT COUNT(*) FROM Users WHERE UserID = @id AND PasswordHash = @h", con))
                    {
                        chk.Parameters.AddWithValue("@id", Session.UserID);
                        chk.Parameters.AddWithValue("@h", Security.Hash(oldPass));
                        if ((int)chk.ExecuteScalar() == 0)
                        {
                            MessageBox.Show("The current password is incorrect.");
                            txtOld.Clear();
                            txtOld.Focus();
                            return;
                        }
                    }

                    using (SqlCommand upd = new SqlCommand(
                        "UPDATE Users SET PasswordHash = @h WHERE UserID = @id", con))
                    {
                        upd.Parameters.AddWithValue("@h", Security.Hash(newPass));
                        upd.Parameters.AddWithValue("@id", Session.UserID);
                        upd.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("Password changed successfully.", "Success",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not change the password.\n\n" + ex.Message);
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}