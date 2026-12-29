SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- Delete any existing version
IF OBJECT_ID('dbo.combineLineageRanksAndNames') IS NOT NULL
    DROP PROCEDURE dbo.combineLineageRanksAndNames
GO

CREATE PROCEDURE dbo.combineLineageRanksAndNames
AS
BEGIN
    SET XACT_ABORT, NOCOUNT ON

    -- Update tmp_lineage with combined rank:name pairs for each row
    UPDATE tl
    SET lineage = combined.combined_lineage
    FROM tmp_lineage tl
    CROSS APPLY (
        SELECT 
            STRING_AGG(
                CONCAT(
                    TRIM(r.value),
                    ':',
                    TRIM(n.value)
                ),
                ';'
            ) WITHIN GROUP (ORDER BY r.ordinal) + ';' AS combined_lineage
        FROM STRING_SPLIT(tl.lineage_ranks, ';', 1) AS r
        CROSS APPLY STRING_SPLIT(tl.lineage_names, ';', 1) AS n
        WHERE r.ordinal = n.ordinal
    ) AS combined

END
GO