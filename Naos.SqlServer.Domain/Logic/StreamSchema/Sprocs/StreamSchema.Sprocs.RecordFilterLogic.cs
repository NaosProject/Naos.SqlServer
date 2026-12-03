// --------------------------------------------------------------------------------------------------------------------
// <copyright file="StreamSchema.Sprocs.RecordFilterLogic.cs" company="Naos Project">
//    Copyright (c) Naos Project 2019. All rights reserved.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Naos.SqlServer.Domain
{
    using System.Diagnostics.CodeAnalysis;
    using Naos.CodeAnalysis.Recipes;
    using Naos.Database.Domain;
    using OBeautifulCode.Type;
    using static System.FormattableString;

    public static partial class StreamSchema
    {
        public static partial class Sprocs
        {
            /// <summary>
            /// Share logic for record filter use.
            /// </summary>
            public static class RecordFilterLogic
            {
                /// <summary>
                /// Shared input parameter names.
                /// </summary>
                [SuppressMessage("Microsoft.Naming", "CA1704:IdentifiersShouldBeSpelledCorrectly", MessageId = "Param", Justification = NaosSuppressBecause.CA1704_IdentifiersShouldBeSpelledCorrectly_SpellingIsCorrectInContextOfTheDomain)]
                public enum InputParamName
                {
                    /// <summary>
                    /// The internal record identifiers as CSV.
                    /// </summary>
                    [SuppressMessage("Microsoft.Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Required for local copies of stored procedure paramters.")]
                    Local_InternalRecordIdsCsv,

                    /// <summary>
                    /// The identifier type identifiers as CSV.
                    /// </summary>
                    [SuppressMessage("Microsoft.Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Required for local copies of stored procedure paramters.")]
                    Local_IdentifierTypeIdsCsv,

                    /// <summary>
                    /// The object type identifiers as CSV.
                    /// </summary>
                    [SuppressMessage("Microsoft.Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Required for local copies of stored procedure paramters.")]
                    Local_ObjectTypeIdsCsv,

                    /// <summary>
                    /// The string identifiers to match as XML (key is string identifier and value is the appropriate type identifier per the <see cref="OBeautifulCode.Type.VersionMatchStrategy"/>).
                    /// </summary>
                    [SuppressMessage("Microsoft.Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Required for local copies of stored procedure paramters.")]
                    Local_StringIdentifiersXml,

                    /// <summary>
                    /// The record tag identifiers as CSV.
                    /// </summary>
                    [SuppressMessage("Microsoft.Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Required for local copies of stored procedure paramters.")]
                    Local_TagIdsToMatchCsv,

                    /// <summary>
                    /// The handling tag identifiers as CSV.
                    /// </summary>
                    [SuppressMessage("Microsoft.Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Required for local copies of stored procedure paramters.")]
                    Local_HandlingTagIdsToMatchCsv,

                    /// <summary>
                    /// The <see cref="HandlingFilter.TagMatchStrategy"/>.
                    /// </summary>
                    [SuppressMessage("Microsoft.Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Required for local copies of stored procedure paramters.")]
                    Local_HandlingTagMatchStrategy,

                    /// <summary>
                    /// The <see cref="RecordFilter.TagMatchStrategy"/>.
                    /// </summary>
                    [SuppressMessage("Microsoft.Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Required for local copies of stored procedure paramters.")]
                    Local_TagMatchStrategy,

                    /// <summary>
                    /// The <see cref="RecordFilter.VersionMatchStrategy"/>.
                    /// </summary>
                    [SuppressMessage("Microsoft.Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Required for local copies of stored procedure paramters.")]
                    Local_VersionMatchStrategy,

                    /// <summary>
                    /// The deprecated identifier event type identifiers as CSV.
                    /// </summary>
                    [SuppressMessage("Microsoft.Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Required for local copies of stored procedure paramters.")]
                    Local_DeprecatedIdEventTypeIdsCsv,

                    /// <summary>
                    /// The <see cref="RecordsToFilterCriteria.RecordsToFilterSelectionStrategy"/>.
                    /// </summary>
                    [SuppressMessage("Microsoft.Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Required for local copies of stored procedure paramters.")]
                    Local_RecordsToFilterSelectionStrategy,

                    /// <summary>
                    /// The <see cref="RecordsToFilterCriteria.VersionMatchStrategy"/>.
                    /// </summary>
                    [SuppressMessage("Microsoft.Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Required for local copies of stored procedure paramters.")]
                    Local_RecordsToFilterVersionMatchStrategy,
                }

                /// <summary>
                /// Builds the stored procedure snippet to be introduced to populate a table of internal record identifiers based on the shared <see cref="InputParamName"/>'s which are a decomposed <see cref="RecordFilter"/> converted to a <see cref="RecordFilterConvertedForStoredProcedure"/>.
                /// </summary>
                /// <param name="streamName">Name of the stream.</param>
                /// <param name="recordIdsToConsiderTable">The record ids to consider table.</param>
                /// <param name="includeHandlingTags">A value indicating whether or not to add handling tag logic.</param>
                /// <param name="includeRecordsToFilterCriteria">A value indicating whether or not to include logic to honor a specified <see cref="RecordsToFilterCriteria"/>.</param>
                /// <returns>Injection SQL for filtering.</returns>
                public static string BuildRecordFilterToBuildRecordsToConsiderTable(
                    string streamName,
                    string recordIdsToConsiderTable,
                    bool includeHandlingTags,
                    bool includeRecordsToFilterCriteria)
                {
                    const string recordTagIdsTable = "RecordTagIdsTable";
                    const string recordIdsMatchingTagsTable = "RecordIdsMatchingTagsTable";
                    const string handlingTagIdsTable = "HandlingTagIdsTable";
                    const string recordIdsMatchingHandlingTagsTable = "RecordIdsMatchingHandlingTagsTable";
                    const string isRecordIdsToConsiderTableInitializedBit = "IsRecordIdsToConsiderTableInitialized";
                    var handlingTagMixIn = !includeHandlingTags
                        ? string.Empty
                        : Invariant(
                            $@"
    -----------------------------------------------------------------
    -- BEGIN APPLY HANDLING TAG FILTER
    -- A record matches when at least one of its handling entries (for any concern) has tags that match
    -- the handling tags per the handling tag match strategy.
    IF (@{InputParamName.Local_HandlingTagIdsToMatchCsv} IS NOT NULL)
    BEGIN
        DECLARE @{handlingTagIdsTable} TABLE([{Tables.Tag.Id.Name}] {new BigIntSqlDataTypeRepresentation().DeclarationInSqlSyntax} NOT NULL)
        INSERT INTO @{handlingTagIdsTable} ([{Tables.Tag.Id.Name}])
        SELECT DISTINCT VALUE FROM STRING_SPLIT(@{InputParamName.Local_HandlingTagIdsToMatchCsv}, ',')

        DECLARE @HandlingTagCount INT
        SELECT @HandlingTagCount = COUNT([{Tables.Tag.Id.Name}]) FROM @{handlingTagIdsTable}

        DECLARE @{recordIdsMatchingHandlingTagsTable} TABLE([{Tables.Record.Id.Name}] {Tables.Record.Id.SqlDataType.DeclarationInSqlSyntax} NOT NULL)
        IF (@{InputParamName.Local_HandlingTagMatchStrategy} = '{TagMatchStrategy.RecordContainsAnyQueryTag}')
        BEGIN
            -- Handling entry has at least one of the query tags.
            INSERT INTO @{recordIdsMatchingHandlingTagsTable} ([{Tables.Record.Id.Name}])
            SELECT DISTINCT h.[{Tables.Handling.RecordId.Name}]
            FROM [{streamName}].[{Tables.HandlingTag.Table.Name}] ht WITH (NOLOCK)
            INNER JOIN @{handlingTagIdsTable} tids ON tids.[{Tables.Tag.Id.Name}] = ht.[{Tables.HandlingTag.TagId.Name}]
            INNER JOIN [{streamName}].[{Tables.Handling.Table.Name}] h WITH (NOLOCK) ON h.[{Tables.Handling.Id.Name}] = ht.[{Tables.HandlingTag.HandlingId.Name}]
        END
        ELSE IF (@{InputParamName.Local_HandlingTagMatchStrategy} = '{TagMatchStrategy.RecordContainsAllQueryTags}')
        BEGIN
            -- Handling entry has every one of the query tags (extra tags on the handling entry are ignored).
            INSERT INTO @{recordIdsMatchingHandlingTagsTable} ([{Tables.Record.Id.Name}])
            SELECT DISTINCT h.[{Tables.Handling.RecordId.Name}]
            FROM [{streamName}].[{Tables.HandlingTag.Table.Name}] ht WITH (NOLOCK)
            INNER JOIN @{handlingTagIdsTable} tids ON tids.[{Tables.Tag.Id.Name}] = ht.[{Tables.HandlingTag.TagId.Name}]
            INNER JOIN [{streamName}].[{Tables.Handling.Table.Name}] h WITH (NOLOCK) ON h.[{Tables.Handling.Id.Name}] = ht.[{Tables.HandlingTag.HandlingId.Name}]
            GROUP BY h.[{Tables.Handling.Id.Name}], h.[{Tables.Handling.RecordId.Name}]
            HAVING COUNT(DISTINCT ht.[{Tables.HandlingTag.TagId.Name}]) = @HandlingTagCount
        END
        ELSE IF (@{InputParamName.Local_HandlingTagMatchStrategy} = '{TagMatchStrategy.RecordContainsAllQueryTagsAndNoneOther}')
        BEGIN
            -- Handling entry has every one of the query tags and no other tags.
            INSERT INTO @{recordIdsMatchingHandlingTagsTable} ([{Tables.Record.Id.Name}])
            SELECT DISTINCT h.[{Tables.Handling.RecordId.Name}]
            FROM [{streamName}].[{Tables.HandlingTag.Table.Name}] ht WITH (NOLOCK)
            INNER JOIN @{handlingTagIdsTable} tids ON tids.[{Tables.Tag.Id.Name}] = ht.[{Tables.HandlingTag.TagId.Name}]
            INNER JOIN [{streamName}].[{Tables.Handling.Table.Name}] h WITH (NOLOCK) ON h.[{Tables.Handling.Id.Name}] = ht.[{Tables.HandlingTag.HandlingId.Name}]
            GROUP BY h.[{Tables.Handling.Id.Name}], h.[{Tables.Handling.RecordId.Name}]
            HAVING COUNT(DISTINCT ht.[{Tables.HandlingTag.TagId.Name}]) = @HandlingTagCount
               AND NOT EXISTS
               (
                   SELECT 1
                   FROM [{streamName}].[{Tables.HandlingTag.Table.Name}] oht WITH (NOLOCK)
                   WHERE oht.[{Tables.HandlingTag.HandlingId.Name}] = h.[{Tables.Handling.Id.Name}]
                     AND oht.[{Tables.HandlingTag.TagId.Name}] NOT IN (SELECT [{Tables.Tag.Id.Name}] FROM @{handlingTagIdsTable})
               )
        END
        ELSE
        BEGIN
            RAISERROR (15600,-1,-1, '{nameof(RecordFilterLogic)}.@{InputParamName.Local_HandlingTagMatchStrategy}')
        END

        IF (@{isRecordIdsToConsiderTableInitializedBit} = 1)
        BEGIN
            DELETE FROM @{recordIdsToConsiderTable} WHERE [{Tables.Record.Id.Name}] NOT IN
            (
                SELECT [{Tables.Record.Id.Name}] FROM @{recordIdsMatchingHandlingTagsTable}
            )
        END
        ELSE
        BEGIN
            SET @{isRecordIdsToConsiderTableInitializedBit} = 1
            INSERT INTO @{recordIdsToConsiderTable} ([{Tables.Record.Id.Name}])
            (
                SELECT [{Tables.Record.Id.Name}] FROM @{recordIdsMatchingHandlingTagsTable}
            )
        END
    END
    -- END APPLY HANDLING TAG FILTER
    -----------------------------------------------------------------
");

                    var recordsToFilterCriteriaMixIn = !includeRecordsToFilterCriteria
                        ? string.Empty
                        : Invariant(
                            $@"
    -----------------------------------------------------------------
    -- BEGIN APPLY RECORDS TO FILTER CRITERIA
    -- The .NET client guarantees that the only other supported value is '{RecordsToFilterSelectionStrategy.All}'.
    -- In that case, there's nothing to do.  If @{isRecordIdsToConsiderTableInitializedBit} = 0, the remaining
    -- filters consider the universe of records available for filtering to be all records.
    IF (@{InputParamName.Local_RecordsToFilterSelectionStrategy} = '{RecordsToFilterSelectionStrategy.LatestById}')
    BEGIN
        INSERT INTO @{recordIdsToConsiderTable}
        SELECT Max(r.[{Tables.Record.Id.Name}])
        FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
        GROUP BY r.[{Tables.Record.StringSerializedId.Name}]

        SET @{isRecordIdsToConsiderTableInitializedBit} = 1
    END
    ELSE
    BEGIN
        IF (@{InputParamName.Local_RecordsToFilterSelectionStrategy} = '{RecordsToFilterSelectionStrategy.LatestByIdAndObjectType}')
        BEGIN
            IF (@{InputParamName.Local_VersionMatchStrategy} = '{VersionMatchStrategy.Any}')
            BEGIN
                INSERT INTO @{recordIdsToConsiderTable}
                SELECT Max(r.[{Tables.Record.Id.Name}])
                FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                GROUP BY r.[{Tables.Record.StringSerializedId.Name}], r.[{Tables.Record.ObjectTypeWithoutVersionId.Name}]
            END
            ELSE
            BEGIN
                INSERT INTO @{recordIdsToConsiderTable}
                SELECT Max(r.[{Tables.Record.Id.Name}])
                FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                GROUP BY r.[{Tables.Record.StringSerializedId.Name}], r.[{Tables.Record.ObjectTypeWithVersionId.Name}]
            END

            SET @{isRecordIdsToConsiderTableInitializedBit} = 1
        END
    END

    -- END APPLY RECORDS TO FILTER CRITERIA
    -----------------------------------------------------------------
");

                    var result = Invariant(
                        $@"
    --------------------------------------------------------------------------------------
    -- BEGIN RECORD FILTER INJECTED SQL - CHANGE IN BUILDING CODE AND PATCH SPROCS      --
    --------------------------------------------------------------------------------------
    /*
    TODO:
       * Consider branch logic for common combos that could be consolidated
       * Consider limiting queries when @{isRecordIdsToConsiderTableInitializedBit} to only Ids in @RecordIdsToConsider, how to deal with delete?
       * Consider copying values of @RecordIdsToConsider to a new table and truncating and overwriting (makes limiting easier), what is perf?
       * remove distinct where possible
    */
    -----------------------------------------------------------------

    -----------------------------------------------------------------
    -- BEGIN PARAM CHECK
    -- Skipping these checks for performance purposes
    -- The .NET client will guarantee non-empty CSV, non-empty XML, and supported Enum values.
    -- Further, .NET client guarantees that CSVs contain distinct values.
    --IF (@{InputParamName.Local_InternalRecordIdsCsv} = '')
    --BEGIN
    --  RAISERROR (15600,-1,-1, '{nameof(RecordFilterLogic)}.@{InputParamName.Local_InternalRecordIdsCsv}')
    --END
    --IF (@{InputParamName.Local_IdentifierTypeIdsCsv} = '')
    --BEGIN
    --  RAISERROR (15600,-1,-1, '{nameof(RecordFilterLogic)}.@{InputParamName.Local_IdentifierTypeIdsCsv}')
    --END
    --IF (@{InputParamName.Local_ObjectTypeIdsCsv} = '')
    --BEGIN
    --  RAISERROR (15600,-1,-1, '{nameof(RecordFilterLogic)}.@{InputParamName.Local_ObjectTypeIdsCsv}')
    --END
    -- IF (@{InputParamName.Local_StringIdentifiersXml} IS NOT NULL) and (@{InputParamName.Local_StringIdentifiersXml}.EXISTS('*') = 0) -- DOES EXISTS('*') do slow XML stuff?
    -- BEGIN
        -- RAISERROR (15600,-1,-1, '{nameof(RecordFilterLogic)}.@{InputParamName.Local_StringIdentifiersXml}')
    -- END
    --IF (@{InputParamName.Local_TagIdsToMatchCsv} = '')
    --BEGIN
    --  RAISERROR (15600,-1,-1, '{nameof(RecordFilterLogic)}.@{InputParamName.Local_TagIdsToMatchCsv}')
    --END
    --IF (@{InputParamName.Local_HandlingTagIdsToMatchCsv} = '')
    --BEGIN
    --  RAISERROR (15600,-1,-1, '{nameof(RecordFilterLogic)}.@{InputParamName.Local_HandlingTagIdsToMatchCsv}')
    --END
    --IF (@{InputParamName.Local_TagMatchStrategy} <> '{TagMatchStrategy.RecordContainsAllQueryTags}')
    --BEGIN
    --  RAISERROR (15600,-1,-1, '{nameof(RecordFilterLogic)}.@{InputParamName.Local_TagMatchStrategy}')
    --END
    --IF (@{InputParamName.Local_VersionMatchStrategy} <> '{VersionMatchStrategy.SpecifiedVersion}' AND @{InputParamName.Local_VersionMatchStrategy} <> '{VersionMatchStrategy.Any}')
    --BEGIN
    --  RAISERROR (15600,-1,-1, '{nameof(RecordFilterLogic)}.@{InputParamName.Local_VersionMatchStrategy}')
    --END
    --IF (@{InputParamName.Local_DeprecatedIdEventTypeIdsCsv} = '')
    --BEGIN
    --  RAISERROR (15600,-1,-1, '{nameof(RecordFilterLogic)}.@{InputParamName.Local_DeprecatedIdEventTypeIdsCsv}')
    --END
    --IF (@{InputParamName.Local_RecordsToFilterSelectionStrategy} <> '{RecordsToFilterSelectionStrategy.All}' AND @{InputParamName.Local_RecordsToFilterSelectionStrategy} <> '{RecordsToFilterSelectionStrategy.LatestById}' AND @{InputParamName.Local_RecordsToFilterSelectionStrategy} <> '{RecordsToFilterSelectionStrategy.LatestByIdAndObjectType}')
    --BEGIN
    --  RAISERROR (15600,-1,-1, '{nameof(RecordFilterLogic)}.@{InputParamName.Local_RecordsToFilterSelectionStrategy}')
    --END
    --IF (@{InputParamName.Local_RecordsToFilterVersionMatchStrategy} <> '{VersionMatchStrategy.SpecifiedVersion}' AND @{InputParamName.Local_VersionMatchStrategy} <> '{VersionMatchStrategy.Any}')
    --BEGIN
    --  RAISERROR (15600,-1,-1, '{nameof(RecordFilterLogic)}.@{InputParamName.Local_RecordsToFilterVersionMatchStrategy}')
    --END
    -- END PARAM CHECK
    -----------------------------------------------------------------

    -----------------------------------------------------------------
    -- BEGIN DECLARE ASSETS
    DECLARE @{recordIdsToConsiderTable} TABLE([{Tables.Record.Id.Name}] {Tables.Record.Id.SqlDataType.DeclarationInSqlSyntax} NOT NULL)
    DECLARE @{isRecordIdsToConsiderTableInitializedBit} BIT
    SET @{isRecordIdsToConsiderTableInitializedBit} = 0
    -- END DECLARE ASSETS
    -----------------------------------------------------------------

{recordsToFilterCriteriaMixIn}

    -----------------------------------------------------------------
    -- BEGIN APPLY INTERNAL RECORD ID FILTER
    IF (@{InputParamName.Local_InternalRecordIdsCsv} IS NOT NULL)
    BEGIN
        IF (@{isRecordIdsToConsiderTableInitializedBit} = 1)
        BEGIN
            DELETE FROM @{recordIdsToConsiderTable} WHERE [{Tables.Record.Id.Name}] NOT IN
            (
                SELECT DISTINCT VALUE FROM STRING_SPLIT(@{InputParamName.Local_InternalRecordIdsCsv}, ',')
            )
        END
        ELSE
        BEGIN
            SET @{isRecordIdsToConsiderTableInitializedBit} = 1
            INSERT INTO @{recordIdsToConsiderTable} ([{Tables.Record.Id.Name}])
            (
                SELECT DISTINCT VALUE FROM STRING_SPLIT(@{InputParamName.Local_InternalRecordIdsCsv}, ',')
            )
        END
    END
    -- END APPLY INTERNAL RECORD ID FILTER
    -----------------------------------------------------------------

    -----------------------------------------------------------------
    -- BEGIN APPLY STRING SERIALIZED ID FILTER
    IF (@{InputParamName.Local_StringIdentifiersXml} IS NOT NULL)
    BEGIN
        IF (@{isRecordIdsToConsiderTableInitializedBit} = 1)
        BEGIN
            IF (@{InputParamName.Local_VersionMatchStrategy} = '{VersionMatchStrategy.Any}')
            BEGIN
                DELETE FROM @{recordIdsToConsiderTable} WHERE [{Tables.Record.Id.Name}] NOT IN
                (
                    SELECT DISTINCT r.[{Tables.Record.Id.Name}]
                    FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                    INNER JOIN [{streamName}].[{Funcs.GetTagsTableVariableFromTagsXml.Name}](@{InputParamName.Local_StringIdentifiersXml}) i
                    ON r.[{Tables.Record.StringSerializedId.Name}] = [{streamName}].[{Funcs.AdjustForPutStringSerializedId.Name}](i.[{Tables.Tag.TagKey.Name}])
                    AND r.[{Tables.Record.IdentifierTypeWithoutVersionId.Name}] = i.[{Tables.Tag.TagValue.Name}]
                )
            END
            ELSE
            BEGIN
                DELETE FROM @{recordIdsToConsiderTable} WHERE [{Tables.Record.Id.Name}] NOT IN
                (
                    SELECT DISTINCT r.[{Tables.Record.Id.Name}]
                    FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                    INNER JOIN [{streamName}].[{Funcs.GetTagsTableVariableFromTagsXml.Name}](@{InputParamName.Local_StringIdentifiersXml}) i
                    ON r.[{Tables.Record.StringSerializedId.Name}] = [{streamName}].[{Funcs.AdjustForPutStringSerializedId.Name}](i.[{Tables.Tag.TagKey.Name}])
                    AND r.[{Tables.Record.IdentifierTypeWithVersionId.Name}] = i.[{Tables.Tag.TagValue.Name}]
                )
            END
        END
        ELSE
        BEGIN
            SET @{isRecordIdsToConsiderTableInitializedBit} = 1
            IF (@{InputParamName.Local_VersionMatchStrategy} = '{VersionMatchStrategy.Any}')
            BEGIN
                INSERT INTO @{recordIdsToConsiderTable} ([{Tables.Record.Id.Name}])
                (
                    SELECT DISTINCT r.[{Tables.Record.Id.Name}]
                    FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                    INNER JOIN [{streamName}].[{Funcs.GetTagsTableVariableFromTagsXml.Name}](@{InputParamName.Local_StringIdentifiersXml}) i
                    ON r.[{Tables.Record.StringSerializedId.Name}] = [{streamName}].[{Funcs.AdjustForPutStringSerializedId.Name}](i.[{Tables.Tag.TagKey.Name}])
                    AND r.[{Tables.Record.IdentifierTypeWithoutVersionId.Name}] = i.[{Tables.Tag.TagValue.Name}]
                )
            END
            ELSE
            BEGIN
                INSERT INTO @{recordIdsToConsiderTable} ([{Tables.Record.Id.Name}])
                (
                    SELECT DISTINCT r.[{Tables.Record.Id.Name}]
                    FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                    INNER JOIN [{streamName}].[{Funcs.GetTagsTableVariableFromTagsXml.Name}](@{InputParamName.Local_StringIdentifiersXml}) i
                    ON r.[{Tables.Record.StringSerializedId.Name}] = [{streamName}].[{Funcs.AdjustForPutStringSerializedId.Name}](i.[{Tables.Tag.TagKey.Name}])
                    AND r.[{Tables.Record.IdentifierTypeWithVersionId.Name}] = i.[{Tables.Tag.TagValue.Name}]
                )
            END
        END
    END
    -- END APPLY STRING SERIALIZED ID FILTER
    -----------------------------------------------------------------

    -----------------------------------------------------------------
    -- BEGIN APPLY ID TYPE FILTER
    IF (@{InputParamName.Local_IdentifierTypeIdsCsv} IS NOT NULL)
    BEGIN
        IF (@{isRecordIdsToConsiderTableInitializedBit} = 1)
        BEGIN
            IF (@{InputParamName.Local_VersionMatchStrategy} = '{VersionMatchStrategy.Any}')
            BEGIN
                DELETE FROM @{recordIdsToConsiderTable} WHERE [{Tables.Record.Id.Name}] NOT IN
                (
                    SELECT DISTINCT r.[{Tables.Record.Id.Name}]
                    FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                    INNER JOIN STRING_SPLIT(@{InputParamName.Local_IdentifierTypeIdsCsv}, ',') i
                    ON r.[{Tables.Record.IdentifierTypeWithoutVersionId.Name}] = i.VALUE
                )
            END
            ELSE
            BEGIN
                DELETE FROM @{recordIdsToConsiderTable} WHERE [{Tables.Record.Id.Name}] NOT IN
                (
                    SELECT DISTINCT r.[{Tables.Record.Id.Name}]
                    FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                    INNER JOIN STRING_SPLIT(@{InputParamName.Local_IdentifierTypeIdsCsv}, ',') i
                    ON r.[{Tables.Record.IdentifierTypeWithVersionId.Name}] = i.VALUE
                )
            END
        END
        ELSE
        BEGIN
            SET @{isRecordIdsToConsiderTableInitializedBit} = 1
            IF (@{InputParamName.Local_VersionMatchStrategy} = '{VersionMatchStrategy.Any}')
            BEGIN
                INSERT INTO @{recordIdsToConsiderTable} ([{Tables.Record.Id.Name}])
                (
                    SELECT DISTINCT r.[{Tables.Record.Id.Name}]
                    FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                    INNER JOIN STRING_SPLIT(@{InputParamName.Local_IdentifierTypeIdsCsv}, ',') i
                    ON r.[{Tables.Record.IdentifierTypeWithoutVersionId.Name}] = i.VALUE
                )
            END
            ELSE
            BEGIN
                INSERT INTO @{recordIdsToConsiderTable} ([{Tables.Record.Id.Name}])
                (
                    SELECT DISTINCT r.[{Tables.Record.Id.Name}]
                    FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                    INNER JOIN STRING_SPLIT(@{InputParamName.Local_IdentifierTypeIdsCsv}, ',') i
                    ON r.[{Tables.Record.IdentifierTypeWithVersionId.Name}] = i.VALUE
                )
            END
        END
    END
    -- END APPLY ID TYPE FILTER
    -----------------------------------------------------------------

    -----------------------------------------------------------------
    -- BEGIN APPLY OBJECT TYPE FILTER
    IF (@{InputParamName.Local_ObjectTypeIdsCsv} IS NOT NULL)
    BEGIN
        IF (@{isRecordIdsToConsiderTableInitializedBit} = 1)
        BEGIN
            IF (@{InputParamName.Local_VersionMatchStrategy} = '{VersionMatchStrategy.Any}')
            BEGIN
                DELETE FROM @{recordIdsToConsiderTable} WHERE [{Tables.Record.Id.Name}] NOT IN
                (
                    SELECT DISTINCT r.[{Tables.Record.Id.Name}]
                    FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                    INNER JOIN STRING_SPLIT(@{InputParamName.Local_ObjectTypeIdsCsv}, ',') i
                    ON r.[{Tables.Record.ObjectTypeWithoutVersionId.Name}] = i.VALUE
                )
            END
            ELSE
            BEGIN
                DELETE FROM @{recordIdsToConsiderTable} WHERE [{Tables.Record.Id.Name}] NOT IN
                (
                    SELECT DISTINCT r.[{Tables.Record.Id.Name}]
                    FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                    INNER JOIN STRING_SPLIT(@{InputParamName.Local_ObjectTypeIdsCsv}, ',') i
                    ON r.[{Tables.Record.ObjectTypeWithVersionId.Name}] = i.VALUE
                )
            END
        END
        ELSE
        BEGIN
            SET @{isRecordIdsToConsiderTableInitializedBit} = 1
            IF (@{InputParamName.Local_VersionMatchStrategy} = '{VersionMatchStrategy.Any}')
            BEGIN
                INSERT INTO @{recordIdsToConsiderTable} ([{Tables.Record.Id.Name}])
                (
                    SELECT DISTINCT r.[{Tables.Record.Id.Name}]
                    FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                    INNER JOIN STRING_SPLIT(@{InputParamName.Local_ObjectTypeIdsCsv}, ',') i
                    ON r.[{Tables.Record.ObjectTypeWithoutVersionId.Name}] = i.VALUE
                )
            END
            ELSE
            BEGIN
                INSERT INTO @{recordIdsToConsiderTable} ([{Tables.Record.Id.Name}])
                (
                    SELECT DISTINCT r.[{Tables.Record.Id.Name}]
                    FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
                    INNER JOIN STRING_SPLIT(@{InputParamName.Local_ObjectTypeIdsCsv}, ',') i
                    ON r.[{Tables.Record.ObjectTypeWithVersionId.Name}] = i.VALUE
                )
            END
        END
    END
    -- END APPLY OBJECT TYPE FILTER
    -----------------------------------------------------------------

    -----------------------------------------------------------------
    -- BEGIN APPLY RECORD TAG FILTER
    IF (@{InputParamName.Local_TagIdsToMatchCsv} IS NOT NULL)
    BEGIN
        DECLARE @{recordTagIdsTable} TABLE([{Tables.Tag.Id.Name}] {new BigIntSqlDataTypeRepresentation().DeclarationInSqlSyntax} NOT NULL)
        INSERT INTO @{recordTagIdsTable} ([{Tables.Tag.Id.Name}])
        SELECT DISTINCT VALUE FROM STRING_SPLIT(@{InputParamName.Local_TagIdsToMatchCsv}, ',')
        DECLARE @RecordTagCount INT
        SELECT @RecordTagCount = COUNT([{Tables.Tag.Id.Name}]) FROM @{recordTagIdsTable}

        DECLARE @{recordIdsMatchingTagsTable} TABLE([{Tables.Record.Id.Name}] {Tables.Record.Id.SqlDataType.DeclarationInSqlSyntax} NOT NULL)
        IF (@{InputParamName.Local_TagMatchStrategy} = '{TagMatchStrategy.RecordContainsAnyQueryTag}')
        BEGIN
            -- Record has at least one of the query tags.
            INSERT INTO @{recordIdsMatchingTagsTable} ([{Tables.Record.Id.Name}])
            SELECT DISTINCT rt.[{Tables.RecordTag.RecordId.Name}]
            FROM [{streamName}].[{Tables.RecordTag.Table.Name}] rt WITH (NOLOCK)
            INNER JOIN @{recordTagIdsTable} tids ON tids.[{Tables.Tag.Id.Name}] = rt.[{Tables.RecordTag.TagId.Name}]
        END
        ELSE IF (@{InputParamName.Local_TagMatchStrategy} = '{TagMatchStrategy.RecordContainsAllQueryTags}')
        BEGIN
            -- Record has every one of the query tags (extra tags on the record are ignored).
            INSERT INTO @{recordIdsMatchingTagsTable} ([{Tables.Record.Id.Name}])
            SELECT rt.[{Tables.RecordTag.RecordId.Name}]
            FROM [{streamName}].[{Tables.RecordTag.Table.Name}] rt WITH (NOLOCK)
            INNER JOIN @{recordTagIdsTable} tids ON tids.[{Tables.Tag.Id.Name}] = rt.[{Tables.RecordTag.TagId.Name}]
            GROUP BY rt.[{Tables.RecordTag.RecordId.Name}]
            HAVING COUNT(DISTINCT rt.[{Tables.RecordTag.TagId.Name}]) = @RecordTagCount
        END
        ELSE IF (@{InputParamName.Local_TagMatchStrategy} = '{TagMatchStrategy.RecordContainsAllQueryTagsAndNoneOther}')
        BEGIN
            -- Record has every one of the query tags and no other tags.
            INSERT INTO @{recordIdsMatchingTagsTable} ([{Tables.Record.Id.Name}])
            SELECT rt.[{Tables.RecordTag.RecordId.Name}]
            FROM [{streamName}].[{Tables.RecordTag.Table.Name}] rt WITH (NOLOCK)
            INNER JOIN @{recordTagIdsTable} tids ON tids.[{Tables.Tag.Id.Name}] = rt.[{Tables.RecordTag.TagId.Name}]
            GROUP BY rt.[{Tables.RecordTag.RecordId.Name}]
            HAVING COUNT(DISTINCT rt.[{Tables.RecordTag.TagId.Name}]) = @RecordTagCount
               AND NOT EXISTS
               (
                   SELECT 1
                   FROM [{streamName}].[{Tables.RecordTag.Table.Name}] ort WITH (NOLOCK)
                   WHERE ort.[{Tables.RecordTag.RecordId.Name}] = rt.[{Tables.RecordTag.RecordId.Name}]
                     AND ort.[{Tables.RecordTag.TagId.Name}] NOT IN (SELECT [{Tables.Tag.Id.Name}] FROM @{recordTagIdsTable})
               )
        END
        ELSE
        BEGIN
            RAISERROR (15600,-1,-1, '{nameof(RecordFilterLogic)}.@{InputParamName.Local_TagMatchStrategy}')
        END

        IF (@{isRecordIdsToConsiderTableInitializedBit} = 1)
        BEGIN
            DELETE FROM @{recordIdsToConsiderTable} WHERE [{Tables.Record.Id.Name}] NOT IN
            (
                SELECT [{Tables.Record.Id.Name}] FROM @{recordIdsMatchingTagsTable}
            )
        END
        ELSE
        BEGIN
            SET @{isRecordIdsToConsiderTableInitializedBit} = 1
            INSERT INTO @{recordIdsToConsiderTable} ([{Tables.Record.Id.Name}])
            (
                SELECT [{Tables.Record.Id.Name}] FROM @{recordIdsMatchingTagsTable}
            )
        END
    END
    -- END APPLY RECORD TAG FILTER
    -----------------------------------------------------------------
    {handlingTagMixIn}
    -----------------------------------------------------------------
    -- BEGIN ADD ALL IDS IF NO FILTER SUPPLIED
    IF (@{isRecordIdsToConsiderTableInitializedBit} <> 1)
    BEGIN
        INSERT INTO @{recordIdsToConsiderTable} ([{Tables.Record.Id.Name}])
        (
            SELECT r.[{Tables.Record.Id.Name}]
            FROM [{streamName}].[{Tables.Record.Table.Name}] r WITH (NOLOCK)
        )
    END
    -- END ADD ALL IDS IF NO FILTER SUPPLIED
    -----------------------------------------------------------------

    -----------------------------------------------------------------
    -- BEGIN REMOVE DEPRECATED IDS FILTER
    IF (@{InputParamName.Local_DeprecatedIdEventTypeIdsCsv} IS NOT NULL)
    BEGIN
        IF (@{InputParamName.Local_VersionMatchStrategy} = '{VersionMatchStrategy.Any}')
        BEGIN
            DELETE FROM @{recordIdsToConsiderTable} WHERE [{Tables.Record.Id.Name}] IN
            (
				SELECT DISTINCT rconsider.[{Tables.Record.Id.Name}] FROM
					(SELECT [{Tables.Record.Id.Name}], [{Tables.Record.StringSerializedId.Name}], [{Tables.Record.IdentifierTypeWithoutVersionId.Name}]
					FROM [{streamName}].[{Tables.Record.Table.Name}]
					WHERE [{Tables.Record.Id.Name}] IN (SELECT [{Tables.Record.Id.Name}] From @{recordIdsToConsiderTable})
					) rconsider
				LEFT JOIN
					(SELECT [{Tables.Record.Id.Name}], [{Tables.Record.StringSerializedId.Name}], [{Tables.Record.IdentifierTypeWithoutVersionId.Name}]
					FROM [{streamName}].[{Tables.Record.Table.Name}]
					WHERE [{Tables.Record.ObjectTypeWithoutVersionId.Name}] IN (SELECT VALUE FROM STRING_SPLIT(@{InputParamName.Local_DeprecatedIdEventTypeIdsCsv}, ','))) rdeprecated
				ON
					rconsider.[{Tables.Record.StringSerializedId.Name}] = rdeprecated.[{Tables.Record.StringSerializedId.Name}]
			    	AND rconsider.[{Tables.Record.IdentifierTypeWithoutVersionId.Name}] = rdeprecated.[{Tables.Record.IdentifierTypeWithoutVersionId.Name}]
					AND rconsider.[{Tables.Record.Id.Name}] <= rdeprecated.[{Tables.Record.Id.Name}]
			    WHERE
  			        rdeprecated.[{Tables.Record.Id.Name}] IS NOT NULL
            )
        END
        ELSE
        BEGIN
            DELETE FROM @{recordIdsToConsiderTable} WHERE [{Tables.Record.Id.Name}] IN
            (
				SELECT DISTINCT rconsider.[{Tables.Record.Id.Name}] FROM
					(SELECT [{Tables.Record.Id.Name}], [{Tables.Record.StringSerializedId.Name}], [{Tables.Record.IdentifierTypeWithVersionId.Name}]
					FROM [{streamName}].[{Tables.Record.Table.Name}]
					WHERE [{Tables.Record.Id.Name}] IN (SELECT [{Tables.Record.Id.Name}] From @{recordIdsToConsiderTable})
					) rconsider
				LEFT JOIN
					(SELECT [{Tables.Record.Id.Name}], [{Tables.Record.StringSerializedId.Name}], [{Tables.Record.IdentifierTypeWithVersionId.Name}]
					FROM [{streamName}].[{Tables.Record.Table.Name}]
					WHERE [{Tables.Record.ObjectTypeWithVersionId.Name}] IN (SELECT VALUE FROM STRING_SPLIT(@{InputParamName.Local_DeprecatedIdEventTypeIdsCsv}, ','))) rdeprecated
				ON 
					rconsider.[{Tables.Record.StringSerializedId.Name}] = rdeprecated.[{Tables.Record.StringSerializedId.Name}]
			    	AND rconsider.[{Tables.Record.IdentifierTypeWithVersionId.Name}] = rdeprecated.[{Tables.Record.IdentifierTypeWithVersionId.Name}]
					AND rconsider.[{Tables.Record.Id.Name}] <= rdeprecated.[{Tables.Record.Id.Name}]
			    WHERE
  			        rdeprecated.[{Tables.Record.Id.Name}] IS NOT NULL
            )
        END
    END
    -- END REMOVE DEPRECATED IDS FILTER
    -----------------------------------------------------------------

    --------------------------------------------------------------------------------------
    -- END RECORD FILTER INJECTED SQL - CHANGE IN BUILDING CODE AND PATCH SPROCS        --
    --------------------------------------------------------------------------------------
");
                    return result;
                }
            }
        }
    }
}
