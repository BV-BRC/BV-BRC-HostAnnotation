

-- Use this query to populate a CSV file containing all annotated host names.
-- Note that common names might be overridden by "temp_annotation_override" (from Elliot's spreadsheet updates)
-- or the iDPCC species dictionary.

-- CSV header: host_text,rank_name,scientific_name,common_name,common_name_synonyms,host_group

SELECT
    ah.host_text,
	ISNULL(TRIM(ah.rank_name), '') AS rank_name,
    ISNULL(TRIM(ah.scientific_name), '') AS scientific_name,
    common_name = TRIM(ISNULL(CASE 
	    WHEN ao.common_name IS NOT NULL THEN ao.common_name
	    WHEN idpcc.common_name IS NOT NULL THEN idpcc.common_name
	    ELSE ah.common_name
    END, '')),
	ISNULL(TRIM(ah.com_name_synonyms), '') AS common_name_synonyms,
	host_group = TRIM(ISNULL(CASE
		WHEN idpcc.Species_Type = 'Non-human mammal' THEN 'Nonhuman Mammal'
		WHEN ISNULL(idpcc.Species_Type, '') <> '' THEN idpcc.Species_Type
		ELSE ah.bvbrc_host_group
	END, ''))

FROM v_annotated_host ah
LEFT JOIN temp_annotation_override ao on ao.host_id = ah.host_id
LEFT JOIN idpcc_species_dictionary idpcc ON (
    idpcc.Host_Species = ah.scientific_name
    AND idpcc.overrides_common_name = 1
)
WHERE ah.host_group_id in (31626, 102726, 103026)
ORDER BY ah.host_text




/* The version prior to 11/09/26 

-- Header row for CSV export: 
-- host_text,rank_name,scientific_name,common_name,com_name_synonyms,lineage,class_sci_name,class_common_name,host_group,taxonomy_db,taxonomy_id
SELECT
	host_text,
	rank_name,
	scientific_name,
	common_name = CASE

		-- Use the BV-BRC common name when the scientific name isn't in iDPCC.
		WHEN in_idpcc = 0 THEN bvbrc_common_name

		-- Use the BV-BRC common name when the scientific name is in iDPCC and the 
		-- BV-BRC common name is an approved iDPCC name.
		WHEN idpcc_filtered_names = filtered_common_name THEN bvbrc_common_name
		WHEN idpcc_filtered_names like filtered_common_name+';%' THEN bvbrc_common_name 
		WHEN idpcc_filtered_names like '%;'+filtered_common_name+';%' THEN bvbrc_common_name
		WHEN idpcc_filtered_names like '%;'+filtered_common_name THEN bvbrc_common_name

		-- Defer to the iDPCC common name when it's different from the BV-BRC common name.
		ELSE ISNULL(idpcc_common_names, '')
	END,
	com_name_synonyms,
	lineage,
	class_sci_name,
	class_common_name,
	ISNULL(bvbrc_host_group, '') AS host_group,
	taxonomy_db,
	taxonomy_id
FROM (
	select
		-- Columns from v_annotated_host
		[host_id],
		h.group_id AS host_group_id,
		host_text,
		score,
		[status],
		rank_name,
		scientific_name,
		common_name AS bvbrc_common_name,
		com_name_synonyms,
		lineage,
		class_sci_name,
		class_common_name,
		bvbrc_host_group,
		taxonomy_db,
		taxonomy_id,

		-- The following columns aren't in v_annotated_host:

		-- Filter the BV-BRC common name for easier comparison with (filtered) iDPCC common names.
		filtered_common_name = REPLACE(REPLACE(REPLACE(REPLACE(common_name, ' sp.', '') , 's', ''), '-', ' '), 'a', 'e'),
		idpcc_common_names,
		idpcc_filtered_names,
		idpcc_host_group,
		in_idpcc = CASE WHEN idpcc.Host_Species IS NULL THEN 0 ELSE 1 END

	FROM v_annotated_host ah
	JOIN hosts h ON h.id = ah.host_id
	LEFT JOIN (

		-- If there are multiple iDPCC common names (multiple records) for a single Host_Species (scientific name), combine
		-- them into a single record as a semicolon-delimited list of common names.
		SELECT isd.Host_Species,
			idpcc_common_names = STRING_AGG(isd.common_name, ';'),
			idpcc_filtered_names = STRING_AGG(
				REPLACE(REPLACE(REPLACE(REPLACE(isd.common_name, ' sp.', '') , 's', ''), '-', ' '), 'a', 'e'),';'),
			idpcc_host_group = MAX(isd.Species_Type)

		FROM idpcc_species_dictionary isd
		GROUP BY isd.Host_Species

	) idpcc ON idpcc.Host_Species = ah.scientific_name
	where h.group_id = @hostGroupID
	AND h.is_valid = 1

) bvbrc_and_idpcc

ORDER BY host_text
*/
