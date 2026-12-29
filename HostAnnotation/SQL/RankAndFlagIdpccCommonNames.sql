
-- This script determines which iDPCC common names can be used to override annotated common names (11/09/26)

-- First clear the flag on all records.
UPDATE idpcc_species_dictionary SET overrides_common_name = 0

-- When there are multiple common names for a give Host_Species, rank them from shortest to longest
-- and flag the shortest common name. Host_Species with a single common name will automatically
-- be flagged.
UPDATE idpcc_species_dictionary SET overrides_common_name = 1
WHERE id IN (
    SELECT id
    FROM (
        SELECT
            id,
            Host_Species,
            common_name,
            ROW_NUMBER() OVER (
                PARTITION BY Host_Species
                ORDER BY LEN(common_name) ASC, common_name
            ) AS row_num
        FROM idpcc_species_dictionary
    ) ranked_names
    WHERE row_num = 1
)
