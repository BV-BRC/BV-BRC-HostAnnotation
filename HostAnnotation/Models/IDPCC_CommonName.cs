
using HostAnnotation.Utilities;

namespace HostAnnotation.Models {

    public class IDPCC_CommonName : UsefulObject {

        [Useful("Host_Common_Name", false)]
        public string? hostCommonName { get; set; }

        [Useful("id", true)]
        public int id { get; set; }


    }
}
