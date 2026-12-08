using Microsoft.Data.SqlClient;
using System.Data;




namespace Findit.Pages.Models
{
    public class DB
    {
        private string connectionString = "Data Source=.; Initial Catalog=findit; Integrated Security=True; TrustServerCertificate=True;";
        public SqlConnection con { get; set; }
        public DB()
        {
            con = new SqlConnection(connectionString);
        }

    }
}
