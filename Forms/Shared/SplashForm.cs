using PharmacyManagement.Forms.Shared;
using System;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace PharmacyManagement
{
    public partial class SplashForm : Form
    {
        public SplashForm()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
            this.Load += SplashForm_Load;
            timer1.Tick += timer1_Tick;
            timer1.Interval = 30;
        }
        private void SplashForm_Load(object sender, EventArgs e)
        {
            lblstatus.Text = "Connecting to database...";
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                }
                lblstatus.Text = "Loading...";
                timer1.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Cannot connect to the database.\n\n" + ex.Message,
                                "Connection error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Application.Exit();
            }
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            if (progressBar1.Value < 100)
            {
                progressBar1.Value += 2;
            }
            else
            {
                timer1.Stop();
                this.Hide();

                LoginForm login = new LoginForm();
                login.FormClosed += (s, args) => this.Close();
                login.Show();
            }
        }

      
    }
}