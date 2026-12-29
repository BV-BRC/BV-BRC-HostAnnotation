

-- Header line for CSV: genome_id,genome_name,host_text,rank_name,scientific_name,common_name,synonyms,bvbrc_host_group


SELECT
	g.genome_id, 
	g.genome_name, 
    ah.host_text AS [host_name],
	ISNULL(TRIM(ah.rank_name), '') AS rank_name,
    ISNULL(TRIM(ah.scientific_name), '') AS scientific_name,
    common_name = TRIM(ISNULL(CASE 
	    WHEN ao.common_name IS NOT NULL THEN ao.common_name
	    WHEN idpcc.common_name IS NOT NULL THEN idpcc.common_name
	    ELSE ah.common_name
    END, '')),
	ISNULL(TRIM(ah.com_name_synonyms), '') AS common_name_synonyms,
	host_group = TRIM(ISNULL(CASE
		WHEN idpcc.Species_Type = 'Non-human mammal' THEN 'Nonhuman mammal'
		WHEN ISNULL(idpcc.Species_Type, '') <> '' THEN idpcc.Species_Type
		ELSE ah.bvbrc_host_group
	END, ''))

FROM genomes_102626 g
JOIN v_annotated_host ah ON ah.host_text = g.host_name
LEFT JOIN temp_annotation_override ao on ao.host_id = ah.host_id
LEFT JOIN idpcc_species_dictionary idpcc ON (
    idpcc.Host_Species = ah.scientific_name
    AND idpcc.overrides_common_name = 1
)
WHERE ah.host_group_id in (31626, 102726, 103026)
ORDER BY CAST(g.genome_id AS FLOAT)

