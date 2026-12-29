
CREATE OR ALTER PROCEDURE [dbo].[addCuratedAlternateNameOrSynonym]
	@hostName NVARCHAR(500),
	@correctName NVARCHAR(500),
	@isAltSpelling BIT
AS
BEGIN
	SET XACT_ABORT, NOCOUNT ON

	-- A constant error code to use when throwing exceptions.
	DECLARE @errorCode AS INT = 50000

	BEGIN TRY

		
		DECLARE @altSpellingTID INT
		DECLARE @altTextFiltered NVARCHAR(500)
		DECLARE @searchTextFiltered NVARCHAR(500)
		DECLARE @synonymTID INT
		DECLARE @typeTID INT

		IF @isAltSpelling IS NULL SET @isAltSpelling = 0

		SET @hostName = TRIM(@hostName)
		IF ISNULL(@hostName, '') = '' THROW @errorCode, 'Invalid host name parameter', 1


		SET @altSpellingTID = (SELECT TOP 1 term_id FROM term WHERE term_full_key = 'curation_type.alternate_spelling')
		SET @synonymTID = (SELECT TOP 1 term_id FROM term WHERE term_full_key = 'curation_type.synonym')

		IF @isAltSpelling = 1 SET @typeTID = @altSpellingTID
		ELSE SET @typeTID = @synonymTID


		IF EXISTS (
			SELECT 1
			FROM curation
			WHERE type_tid IN (@altSpellingTID, @synonymTID)
			AND search_text = @hostName
		) 
		BEGIN
			print 'Already in the curation table'
			RETURN
		END
		
		IF EXISTS (
			SELECT 1
			FROM taxon_name tn 
			WHERE tn.name = @hostName
		) 
		BEGIN
			print 'This hostname is in taxon_name'
			RETURN
		END

		IF NOT EXISTS (
			SELECT 1
			FROM taxon_name tn 
			WHERE tn.name = @correctName
		) 
		BEGIN
			print 'The "correct name" is NOT in taxon_name'
			RETURN
		END


		SET @altTextFiltered = dbo.filterHostText(@correctName)
		SET @searchTextFiltered = dbo.filterHostText(@hostName)


		INSERT INTO curation (
			alternate_text,
			alternate_text_filtered,
			is_valid,
			search_text,
			search_text_filtered,
			type_tid
		) VALUES (
			@correctName,
			@altTextFiltered,
			1,
			@hostName,
			@searchTextFiltered,
			@typeTID
		)

		select * from v_curation where search_text = @hostName


		
	
	END TRY
	BEGIN CATCH
		DECLARE @errorMsg AS VARCHAR(200) = ERROR_MESSAGE()
		RAISERROR(@errorMsg, 18, 1)
	END CATCH 
END
GO

