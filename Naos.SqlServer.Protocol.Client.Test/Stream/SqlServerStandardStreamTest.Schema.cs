// --------------------------------------------------------------------------------------------------------------------
// <copyright file="SqlServerStandardStreamTest.Schema.cs" company="Naos Project">
//     Copyright (c) Naos Project 2019. All rights reserved.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Naos.SqlServer.Protocol.Client.Test
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using FakeItEasy;
    using Naos.Database.Domain;
    using Naos.SqlServer.Domain;
    using OBeautifulCode.Assertion.Recipes;
    using OBeautifulCode.AutoFakeItEasy;
    using OBeautifulCode.String.Recipes;
    using OBeautifulCode.Type;
    using Xunit;
    using static System.FormattableString;

    public static partial class SqlServerStandardStreamTest
    {
        private static readonly SqlServerStandardStream SharedStream = BuildCreatedStream();

        [Fact]
        public static void PutWithId___Should_throw_InvalidOperationException___When_tag_key_is_too_long()
        {
            // Arrange

            var tags = new[]
            {
                new NamedValue<string>(new string('a', StreamSchema.Tables.Tag.TagKeyMaxLength + 1), A.Dummy<string>()),
            };

            // Act
            var actual = Record.Exception(() => SharedStream.PutWithId(A.Dummy<string>(), A.Dummy<MyObject>(), tags));

            // Assert
            actual.AsTest().Must().BeOfType<InvalidOperationException>();
            actual.Message.AsTest().Must().BeEqualTo(Invariant($"Tag Name exceeds the maximum allowed length of {StreamSchema.Tables.Tag.TagKeyMaxLength}."));
        }

        [Fact]
        public static void PutWithId___Should_throw_InvalidOperationException___When_tag_value_is_too_long()
        {
            // Arrange
            var tags = new[]
            {
                new NamedValue<string>(A.Dummy<string>(), new string('a', StreamSchema.Tables.Tag.TagValueMaxLength + 1)),
            };

            // Act
            var actual = Record.Exception(() => SharedStream.PutWithId(A.Dummy<string>(), A.Dummy<MyObject>(), tags));

            // Assert
            actual.AsTest().Must().BeOfType<InvalidOperationException>();
            actual.Message.AsTest().Must().BeEqualTo(Invariant($"Tag Value exceeds the maximum allowed length of {StreamSchema.Tables.Tag.TagValueMaxLength}."));
        }

        [Fact]
        public static void GetLatestObjectById___Should_throw_InvalidOperationException___When_tag_key_is_too_long()
        {
            // Arrange

            var tags = new[]
            {
                new NamedValue<string>(new string('a', StreamSchema.Tables.Tag.TagKeyMaxLength + 1), A.Dummy<string>()),
            };

            // Act
            var actual = Record.Exception(() => SharedStream.GetLatestObjectById<string, MyObject>(A.Dummy<string>(), tagsToMatch: tags));

            // Assert
            actual.AsTest().Must().BeOfType<InvalidOperationException>();
            actual.Message.AsTest().Must().BeEqualTo(Invariant($"Tag Name exceeds the maximum allowed length of {StreamSchema.Tables.Tag.TagKeyMaxLength}."));
        }

        [Fact]
        public static void GetLatestObjectById___Should_throw_InvalidOperationException___When_tag_value_is_too_long()
        {
            // Arrange
            var tags = new[]
            {
                new NamedValue<string>(A.Dummy<string>(), new string('a', StreamSchema.Tables.Tag.TagValueMaxLength + 1)),
            };

            // Act
            var actual = Record.Exception(() => SharedStream.GetLatestObjectById<string, MyObject>(A.Dummy<string>(), tagsToMatch: tags));

            // Assert
            actual.AsTest().Must().BeOfType<InvalidOperationException>();
            actual.Message.AsTest().Must().BeEqualTo(Invariant($"Tag Value exceeds the maximum allowed length of {StreamSchema.Tables.Tag.TagValueMaxLength}."));
        }

        [Fact]
        public static void PutWithId___Should_not_throw___When_tag_key_is_max_length()
        {
            // Arrange
            var tags = new[]
            {
                new NamedValue<string>(new string('a', StreamSchema.Tables.Tag.TagKeyMaxLength), A.Dummy<string>()),
            };

            // Act
            var actual = Record.Exception(() => SharedStream.PutWithId(A.Dummy<string>(), A.Dummy<MyObject>(), tags));

            // Assert
            actual.AsTest().Must().BeNull();
        }

        [Fact]
        public static void PutWithId___Should_not_throw___When_tag_value_is_max_length()
        {
            // Arrange
            var tags = new[]
            {
                new NamedValue<string>(A.Dummy<string>(), new string('a', StreamSchema.Tables.Tag.TagValueMaxLength)),
            };

            // Act
            var actual = Record.Exception(() => SharedStream.PutWithId(A.Dummy<string>(), A.Dummy<MyObject>(), tags));

            // Assert
            actual.AsTest().Must().BeNull();
        }

        [Fact]
        public static void GetLatestObjectById___Should_not_throw___When_tag_key_is_max_length()
        {
            // Arrange

            var tags = new[]
            {
                new NamedValue<string>(new string('a', StreamSchema.Tables.Tag.TagKeyMaxLength), A.Dummy<string>()),
            };

            // Act
            var actual = Record.Exception(() => SharedStream.GetLatestObjectById<string, MyObject>(A.Dummy<string>(), tagsToMatch: tags));

            // Assert
            actual.AsTest().Must().BeNull();
        }

        [Fact]
        public static void GetLatestObjectById___Should_not_throw___When_tag_value_is_max_length()
        {
            // Arrange
            var tags = new[]
            {
                new NamedValue<string>(A.Dummy<string>(), new string('a', StreamSchema.Tables.Tag.TagValueMaxLength)),
            };

            // Act
            var actual = Record.Exception(() => SharedStream.GetLatestObjectById<string, MyObject>(A.Dummy<string>(), tagsToMatch: tags));

            // Assert
            actual.AsTest().Must().BeNull();
        }

        [Fact]
        public static void GetLatestObjectById___Should_return_expected_object____When_matching_on_tag_within_a_large_set_of_tags()
        {
            // Arrange
            var tags = Some.ReadOnlyDummies<Guid>(1000)
                .Select(_ => new NamedValue<string>("some-tag-key", _.ToStringInvariantPreferred()))
                .ToList();

            var expected = new MyObject(A.Dummy<string>(), A.Dummy<string>());

            SharedStream.PutWithId("some-id", expected, tags);

            // Act
            var actual = SharedStream.GetLatestObjectById<string, MyObject>("some-id", tagsToMatch: new[] { tags[500] });

            // Assert
            actual.Id.AsTest().Must().BeEqualTo(expected.Id);
            actual.Field.AsTest().Must().BeEqualTo(expected.Field);
        }

        [Fact]
        public static void GetTagsByIds___Should_return_each_tag_once___When_tag_ids_contain_duplicates()
        {
            // Arrange
            var stream = BuildCreatedStream();

            var sqlServerLocator = (SqlServerLocator)stream.ResourceLocatorProtocols.Execute(new GetAllResourceLocatorsOp()).Single();

            var tagA = new NamedValue<string>("tag-a", "value-a");
            var tagB = new NamedValue<string>("tag-b", "value-b");

            // Records put by older clients can have duplicate tag ids.
            var tagIds = stream.GetIdsAddIfNecessaryTag(sqlServerLocator, new[] { tagA, tagB });
            var duplicatedTagIds = tagIds.Concat(tagIds).ToList();

            // A new instance of the same stream starts with an empty tag cache, so its lookups go to the database.
            var streamWithEmptyTagCache = BuildCreatedStream(stream.Name);

            // Act
            var actualFromCache = stream.GetTagsByIds(sqlServerLocator, duplicatedTagIds);
            var actualFromDatabase = streamWithEmptyTagCache.GetTagsByIds(sqlServerLocator, duplicatedTagIds);

            // Assert
            actualFromCache.AsTest().Must().BeUnorderedEqualTo(new[] { tagA, tagB });
            actualFromDatabase.AsTest().Must().BeUnorderedEqualTo(new[] { tagA, tagB });
        }

        [Fact]
        public static void GetHandlingStatuses___Should_match_handling_tags_using_RecordContainsAllQueryTags___When_HandlingTagMatchStrategy_parameter_is_not_passed()
        {
            // Arrange
            var stream = BuildCreatedStream();

            var sqlServerLocator = (SqlServerLocator)stream.ResourceLocatorProtocols.Execute(new GetAllResourceLocatorsOp()).Single();

            var concern = "test-concern";

            var tagA = new NamedValue<string>("tag-a", "value-a");
            var tagB = new NamedValue<string>("tag-b", "value-b");

            stream.PutWithId("id-1", A.Dummy<NamedResourceLocator>());
            stream.PutWithId("id-2", A.Dummy<NamedResourceLocator>());

            stream.Execute(new StandardTryHandleRecordOp(concern, new RecordFilter(internalRecordIds: new[] { 1L }), tags: new[] { tagA }));
            stream.Execute(new StandardTryHandleRecordOp(concern, new RecordFilter(internalRecordIds: new[] { 2L }), tags: new[] { tagA, tagB }));

            var handlingTagIdsCsv = string.Join(",", stream.GetIdsAddIfNecessaryTag(sqlServerLocator, new[] { tagA, tagB }));

            var noRecordFilter = new RecordFilterConvertedForStoredProcedure(null, null, null, null, null, TagMatchStrategy.RecordContainsAllQueryTags, VersionMatchStrategy.Any, null);

            var operationWithAny = StreamSchema.Sprocs.GetHandlingStatuses.BuildExecuteStoredProcedureOp(
                stream.Name,
                concern,
                noRecordFilter,
                null,
                handlingTagIdsCsv,
                TagMatchStrategy.RecordContainsAnyQueryTag);

            // Simulates a client that predates the HandlingTagMatchStrategy parameter.
            var operationWithoutHandlingTagMatchStrategy = new ExecuteStoredProcedureOp(
                operationWithAny.Name,
                operationWithAny.Parameters
                    .Where(_ => _.Name != nameof(StreamSchema.Sprocs.GetHandlingStatuses.InputParamName.HandlingTagMatchStrategy))
                    .ToList());

            var sqlProtocol = stream.BuildSqlOperationsProtocol(sqlServerLocator);

            IReadOnlyCollection<long> GetActual(ExecuteStoredProcedureOp operation) => sqlProtocol
                .Execute(operation)
                .OutputParameters[nameof(StreamSchema.Sprocs.GetHandlingStatuses.OutputParamName.RecordIdHandlingStatusXml)]
                .GetValueOfType<string>()
                .GetTagsFromXmlString()
                .Select(_ => long.Parse(_.Name, CultureInfo.InvariantCulture))
                .ToList();

            // Act
            var actualWithoutHandlingTagMatchStrategy = GetActual(operationWithoutHandlingTagMatchStrategy);
            var actualWithAny = GetActual(operationWithAny);

            // Assert
            actualWithoutHandlingTagMatchStrategy.AsTest().Must().BeUnorderedEqualTo(new long[] { 2 });
            actualWithAny.AsTest().Must().BeUnorderedEqualTo(new long[] { 1, 2 });
        }
    }
}