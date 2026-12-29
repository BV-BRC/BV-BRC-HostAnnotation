
using HostAnnotation.Utilities;

namespace HostAnnotation.Models {

    public class AnnotatedCommonName : UsefulObject {

        // The annotated host's ID
        [Useful("ah_id", true)]
        public int annotatedHostID { get; set; }

        // The common name of the taxonomic class
        [Useful("class_common_name", false)]
		public string? classCommonName { get; set; }

        // The host's common name
        [Useful("common_name", true)]
        public string? commonName { get; set; }

        // The host's common name synonyms
        [Useful("com_name_synonyms", false)]
        public string? synonyms { get; set; }

    }
}
