namespace PharmacyManagement.Classes
{
    public static class Session
    {
        public static int UserID, StaffID, CustomerID;
        
        public static string UserName, Role, FullName;

        public static void Clear()
        {
            UserID = StaffID = CustomerID = 0;
            UserName = Role = FullName = null;
        }
    }
}
