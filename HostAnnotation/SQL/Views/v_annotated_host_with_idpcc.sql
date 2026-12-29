
-- CREATE OR ALTER VIEW dbo.v_annotated_host_with_idpcc AS

-- CSV header: genbank_host,scientific_name,rank_name,common_name,idpcc_common_name,com_name_synonyms,lineage,class_sci_name,class_common_name,bvbrc_host_group,idpcc_species_type,taxonomy_db,taxonomy_id

	SELECT 
		h.text AS genbank_host,
		ah.scientific_name,
		ah.rank_name,
		
		common_name = CASE
			WHEN ah.common_name IS NULL THEN ''
			WHEN ah.common_name = 'cattle' THEN 'cow'
			ELSE ah.common_name
		END,

		idpcc_common_name = ISNULL((
			SELECT TOP 1 host_common_name
			FROM idpcc_species_dictionary isd
			WHERE isd.Host_Species = ah.scientific_name
		),''),

		ISNULL(ah.com_name_synonyms,'') AS com_name_synonyms,
	
		tl.lineage,
	
		ISNULL(tl.class_name, '') AS class_sci_name,
		ISNULL(ah.class_common_name, '') AS class_common_name,

		ISNULL(tl.host_group, '') as bvbrc_host_group,

		idpcc_species_type = ISNULL((
			SELECT TOP 1 isd.Species_Type
			FROM idpcc_species_dictionary isd
			WHERE isd.Host_Species = ah.scientific_name
		),''),

		ah.taxonomy_db,
		taxonomy_id = CASE
			WHEN ah.taxonomy_db = 'ebird' THEN ''
			ELSE CAST(ah.taxonomy_id AS VARCHAR(12))
		END

	FROM v_annotated_host ah
	JOIN hosts h ON h.id = ah.[host_id]
	LEFT JOIN v_tmp_lineage tl ON (
		tl.taxonomy_db = ah.taxonomy_db
		AND tl.taxonomy_id = ah.taxonomy_id
	)
	WHERE h.group_id = 031626
	order by host_text
