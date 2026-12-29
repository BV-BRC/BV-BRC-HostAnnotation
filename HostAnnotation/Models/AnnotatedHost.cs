

using System.Text;
using HostAnnotation.Common;
using HostAnnotation.Utilities;

namespace HostAnnotation.Models {

    public class AnnotatedHost : UsefulObject {

        [Useful("ah_id", true)]
        public int ahID { get; set; }

        [Useful("bvbrc_host_group", false)]
        public string? bvbrcHostGroup { get; set; }

        [Useful("class_common_name", false)]
        public string? classCommonName { get; set; }

        [Useful("class_sci_name", false)]
        public string? classScientificName { get; set; }

        [Useful("common_name", false)]
        public string? commonName { get; set; }

        [Useful("com_name_synonyms", false)]
        public string? commonNameSynonyms { get; set; }

        [Useful("host_group_id", false)]
        public int? hostGroupID { get; set; }

        [Useful("host_id", true)]
        public int hostID { get; set; }

        [Useful("host_text", true)]
        public string hostText { get; set; }

        [Useful("lineage", false)]
        public string? lineage { get; set; }

        [Useful("rank_name", false)]
        public string? rankName { get; set; }

        [Useful("scientific_name", false)]
        public string? scientificName { get; set; }
 
        [Useful("score", false)]
        public double? score { get; set; }

        [Useful("status", false)]
        public string? status { get; set; }

        [Useful("status_details", false)]
        public string? statusDetails { get; set; }

        [Useful("taxonomy_db", true)]
        public Terms.taxonomy_db taxonomyDB { get; set; }

        [Useful("taxonomy_id", true)]
        public int taxonomyID { get; set; }

        

        
        public static string generatePartialQuery() {

            var sql = new StringBuilder();
            sql.AppendLine("ah_id, ");
            sql.AppendLine("bvbrc_host_group, ");
            sql.AppendLine("class_common_name, ");
            sql.AppendLine("class_sci_name, ");
            sql.AppendLine("common_name, ");
            sql.AppendLine("com_name_synonyms, ");
            sql.AppendLine("host_group_id, ");
            sql.AppendLine("host_id, ");
            sql.AppendLine("host_text, ");
            sql.AppendLine("lineage, ");
            sql.AppendLine("rank_name, ");
            sql.AppendLine("scientific_name, ");
            sql.AppendLine("score, ");
            sql.AppendLine("status, ");
            sql.AppendLine("status_details, ");
            sql.AppendLine("taxonomy_db, ");
            sql.AppendLine("taxonomy_id ");

            sql.AppendLine("FROM v_annotated_host ");

            return sql.ToString();
        }

    }
}
