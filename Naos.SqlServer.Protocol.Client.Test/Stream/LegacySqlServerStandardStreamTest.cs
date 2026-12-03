// --------------------------------------------------------------------------------------------------------------------
// <copyright file="LegacySqlServerStandardStreamTest.cs" company="Naos Project">
//     Copyright (c) Naos Project 2019. All rights reserved.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Naos.SqlServer.Protocol.Client.Test
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Diagnostics.CodeAnalysis;
    using System.Globalization;
    using System.Linq;
    using System.Threading.Tasks;
    using FakeItEasy;
    using Naos.CodeAnalysis.Recipes;
    using Naos.Configuration.Domain;
    using Naos.Database.Domain;
    using Naos.SqlServer.Domain;
    using Naos.SqlServer.Serialization.Bson;
    using Naos.SqlServer.Serialization.Json;
    using OBeautifulCode.Assertion.Recipes;
    using OBeautifulCode.Representation.System;
    using OBeautifulCode.Serialization;
    using OBeautifulCode.Serialization.Json;
    using OBeautifulCode.Serialization.Recipes;
    using OBeautifulCode.String.Recipes;
    using OBeautifulCode.Type;
    using Xunit;
    using Xunit.Abstractions;
    using static System.FormattableString;

    public class LegacySqlServerStandardStreamTest
    {
        private const string DatabaseName = "master";  // change to locally created database name for local testing
        private const string InstanceName = "SQL2017"; // set to null for local testing

        private readonly ITestOutputHelper testOutputHelper;

        public LegacySqlServerStandardStreamTest(
            ITestOutputHelper testOutputHelper)
        {
            this.testOutputHelper = testOutputHelper;
        }

        [SuppressMessage("Microsoft.Naming", "CA1704:IdentifiersShouldBeSpelledCorrectly", MessageId = "Sproc", Justification = "Name is preferred in context.")]
        [SuppressMessage("Microsoft.Performance", "CA1822:MarkMembersAsStatic", Justification = "Might use testHelper.")]
        [Fact]
        public void GetSprocCreationScript()
        {
            var script = StreamSchema.Sprocs.GetDistinctStringSerializedIds.BuildCreationScript(nameof(this.GetSprocCreationScript));
            this.testOutputHelper.WriteLine(script);
        }

        [SuppressMessage("Microsoft.Performance", "CA1822:MarkMembersAsStatic", Justification = "Might use testHelper.")]
        [Fact(Skip = "Local testing only.")]
        public void TestBinary()
        {
            // TODO: finish this
            throw new NotImplementedException();
        }

        [SuppressMessage("Microsoft.Performance", "CA1822:MarkMembersAsStatic", Justification = "Might use testHelper.")]
        [Fact(Skip = "Local testing only.")]
        public void TestRandom()
        {
            // TODO: finish this
            throw new NotImplementedException();
        }

        [SuppressMessage("Microsoft.Performance", "CA1822:MarkMembersAsStatic", Justification = "Might use testHelper.")]
        [Fact(Skip = "For creating a new test database")]
        public static void CreateStreamsTestingDatabase()
        {
            var sqlServerLocator = GetSqlServerLocator();
            var configuration = SqlServerDatabaseDefinition.BuildDatabaseConfigurationUsingDefaultsAsNecessary("Streams1", @"D:\SQL\");
            var createDatabaseOp = new CreateDatabaseOp(configuration, ExistingDatabaseStrategy.Throw);
            var protocol = new SqlOperationsProtocol(sqlServerLocator);
            protocol.Execute(createDatabaseOp);
        }

        [SuppressMessage("Microsoft.Performance", "CA1804:RemoveUnusedLocals", MessageId = "ex", Justification = "Showing return value.")]
        [Fact(Skip = "For testing creating a new database")]
        public static void CreateDatabase_ExistingDatabaseTest()
        {
            var sqlServerLocatorCopy = GetSqlServerLocator();
            var sqlServerLocator = sqlServerLocatorCopy.DeepCloneWithDatabaseName("Monkey");
            var protocol = new SqlOperationsProtocol(sqlServerLocator);
            var configuration = SqlServerDatabaseDefinition.BuildDatabaseConfigurationUsingDefaultsAsNecessary(sqlServerLocator.DatabaseName, @"D:\SQL\");

            var createDatabaseOpThrow = new CreateDatabaseOp(configuration, ExistingDatabaseStrategy.Throw);
            var createDatabaseOpSkip = new CreateDatabaseOp(configuration, ExistingDatabaseStrategy.Skip);

            protocol.Execute(createDatabaseOpThrow);
            protocol.Execute(createDatabaseOpSkip);
            var ex = Record.Exception(() => protocol.Execute(createDatabaseOpThrow));
        }

        [Fact(Skip = "Deadlocks every time.")]
        public void TestConcurrent()
        {
            var streamName = nameof(this.TestConcurrent) + Guid.NewGuid().ToStringInvariantPreferred().Substring(0, 5);

            var serializerRepresentation = GetSerializerRepresentation();
            var tags = new List<NamedValue<string>>
                       {
                           new NamedValue<string>("ChangeSet", Guid.NewGuid().ToString().ToUpperInvariant()),
                       };
            var timestampUtc = DateTime.UtcNow;
            var payloadType = typeof(byte[]).ToRepresentation();
            var metadata = new StreamRecordMetadata(
                Guid.NewGuid().ToString().ToUpperInvariant(),
                serializerRepresentation,
                typeof(string).ToRepresentation().ToWithAndWithoutVersion(),
                payloadType.ToWithAndWithoutVersion(),
                tags,
                timestampUtc,
                timestampUtc);

            var payload = new BinaryStreamRecordPayload(new byte[3000000]);
            var putOp = new StandardPutRecordOp(metadata, payload);
            var commandTimeout = TimeSpan.FromSeconds(1000);
            var listOfStreams = Enumerable.Range(1, 10)
                                          .Select(
                                               _ => GetCreatedSqlServerStandardStream(
                                                   streamName,
                                                   commandTimeout,
                                                   RecordTagAssociationManagementStrategy.ExternallyManaged))
                                          .ToList();

            var times = new ConcurrentBag<TimeSpan>();
            Parallel.ForEach(
                listOfStreams,
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = 2,
                },
                _ =>
                {
                    var stopwatch = new Stopwatch();
                    for (var idx = 0;
                        idx < 100;
                        idx++)
                    {
                        stopwatch.Reset();
                        stopwatch.Start();
                        _.Execute(putOp);
                        stopwatch.Stop();
                        times.Add(stopwatch.Elapsed);
                    }
                });

            var averageSeconds = times.Average(_ => _.TotalSeconds);
            var minSeconds = times.Min(_ => _.TotalSeconds);
            var maxSeconds = times.Max(_ => _.TotalSeconds);

            this.testOutputHelper.WriteLine(Invariant($"{nameof(averageSeconds)}: {averageSeconds}, {nameof(minSeconds)}: {minSeconds}, {nameof(maxSeconds)}: {maxSeconds}, "));
            foreach (var time in times)
            {
                this.testOutputHelper.WriteLine(time.TotalSeconds.ToString(CultureInfo.InvariantCulture));
            }
        }

        [SuppressMessage("Microsoft.Naming", "CA1704:IdentifiersShouldBeSpelledCorrectly", MessageId = "Versionless", Justification = "Name is preferred in context.")]
        [Fact]
        public static void TestRecordFilterHonorsBothVersionAndVersionlessTypeRepresentations()
        {
            var streamName = nameof(TestRecordFilterHonorsBothVersionAndVersionlessTypeRepresentations) + Guid.NewGuid().ToStringInvariantPreferred().Substring(0, 5);
            var stream = GetCreatedSqlServerStandardStream(streamName);

            var key = Guid.NewGuid().ToString().ToUpperInvariant();
            var serializedKey = stream.IdSerializer.SerializeToString(key);
            var firstObject = new MyObject("test", "typeless");
            stream.PutWithId(key, firstObject);

            // With version
            var getWithVersionByIdType = stream.Execute(
                new StandardGetLatestRecordOp(
                    new RecordFilter(
                        idTypes: new[]
                                 {
                                     typeof(string).ToRepresentation(),
                                 },
                        versionMatchStrategy: VersionMatchStrategy.SpecifiedVersion)));
            getWithVersionByIdType.MustForTest().NotBeNull();

            var getWithVersionByObjectType = stream.Execute(
                new StandardGetLatestRecordOp(
                    new RecordFilter(
                        objectTypes: new[]
                                 {
                                     typeof(MyObject).ToRepresentation(),
                                 },
                        versionMatchStrategy: VersionMatchStrategy.SpecifiedVersion)));
            getWithVersionByObjectType.MustForTest().NotBeNull();

            var getWithVersionById = stream.Execute(
                new StandardGetLatestRecordOp(
                    new RecordFilter(
                        ids: new[]
                             {
                                 new StringSerializedIdentifier(serializedKey, typeof(string).ToRepresentation()),
                             },
                        versionMatchStrategy: VersionMatchStrategy.SpecifiedVersion)));
            getWithVersionById.MustForTest().NotBeNull();

            var getWithVersionWithDeprecated = stream.Execute(
                new StandardGetLatestRecordOp(
                    new RecordFilter(
                        deprecatedIdTypes: new[]
                                           {
                                               typeof(MyObject).ToRepresentation(),
                                           },
                        versionMatchStrategy: VersionMatchStrategy.SpecifiedVersion)));
            getWithVersionWithDeprecated.MustForTest().BeNull();

            // Without version
            var getWithoutVersionByIdType = stream.Execute(
                new StandardGetLatestRecordOp(
                    new RecordFilter(
                        idTypes: new[]
                                 {
                                     typeof(string).ToRepresentation().RemoveAssemblyVersions(),
                                 },
                        versionMatchStrategy: VersionMatchStrategy.Any)));
            getWithoutVersionByIdType.MustForTest().NotBeNull();

            var getWithoutVersionByObjectType = stream.Execute(
                new StandardGetLatestRecordOp(
                    new RecordFilter(
                        objectTypes: new[]
                                 {
                                     typeof(MyObject).ToRepresentation().RemoveAssemblyVersions(),
                                 },
                        versionMatchStrategy: VersionMatchStrategy.Any)));
            getWithoutVersionByObjectType.MustForTest().NotBeNull();

            var getWithoutVersionById = stream.Execute(
                new StandardGetLatestRecordOp(
                    new RecordFilter(
                        ids: new[]
                             {
                                 new StringSerializedIdentifier(serializedKey, typeof(string).ToRepresentation().RemoveAssemblyVersions()),
                             },
                        versionMatchStrategy: VersionMatchStrategy.Any)));
            getWithoutVersionById.MustForTest().NotBeNull();

            var getWithVersionWithoutDeprecated = stream.Execute(
                new StandardGetLatestRecordOp(
                    new RecordFilter(
                        deprecatedIdTypes: new[]
                                           {
                                               typeof(MyObject).ToRepresentation().RemoveAssemblyVersions(),
                                           },
                        versionMatchStrategy: VersionMatchStrategy.Any)));
            getWithVersionWithoutDeprecated.MustForTest().BeNull();
        }

        [Fact]
        public static void ExistingRecordStrategyTestForPutRecord()
        {
            var streamName = nameof(ExistingRecordStrategyTestForPutRecord) + Guid.NewGuid().ToStringInvariantPreferred().Substring(0, 5);
            var stream = GetCreatedSqlServerStandardStream(streamName);

            stream.Execute(
                new CreateStreamUserOp(
                    stream.Name + "ReadOnly",
                    stream.Name + "ReadOnly-User",
                    "sadSDfj1823#$@782937423a",
                    StreamAccessKinds.Read,
                    true));

            var key = Guid.NewGuid().ToString().ToUpperInvariant();
            var firstValue = "Testing again.";
            var firstTags = new List<NamedValue<string>>
                            {
                                new NamedValue<string>(nameof(MyObject.Field), firstValue),
                            };

            var firstObject = new MyObject(key, firstValue);

            StreamRecordMetadata<string> result;
            result = stream.GetLatestRecordMetadataById(key);
            result.MustForTest().BeNull();
            stream.PutWithId(key, firstObject);
            result = stream.GetLatestRecordMetadataById(key);
            var firstRecordTimestamp = result.TimestampUtc;
            result.MustForTest().NotBeNull();
            result.TypeRepresentationOfObject.WithVersion.MustForTest().BeEqualTo(typeof(MyObject).ToRepresentation());

            stream.PutWithId(key, "hello", firstTags, ExistingRecordStrategy.DoNotWriteIfFoundById);
            result = stream.GetLatestRecordMetadataById(key);
            result.TimestampUtc.MustForTest().BeEqualTo(firstRecordTimestamp);

            stream.PutWithId(key, "hello", firstTags, ExistingRecordStrategy.DoNotWriteIfFoundByIdAndType);
            result = stream.GetLatestRecordMetadataById(key);
            var secondRecordTimestamp = result.TimestampUtc;
            result.TimestampUtc.MustForTest().NotBeEqualTo(firstRecordTimestamp);
            result.TypeRepresentationOfObject.WithVersion.MustForTest().BeEqualTo(typeof(string).ToRepresentation());

            stream.PutWithId(key, "hello", firstTags, ExistingRecordStrategy.DoNotWriteIfFoundByIdAndType);
            result = stream.GetLatestRecordMetadataById(key);
            result.TimestampUtc.MustForTest().BeEqualTo(secondRecordTimestamp);
            result.TypeRepresentationOfObject.WithVersion.MustForTest().BeEqualTo(typeof(string).ToRepresentation());

            stream.PutWithId(key, "hello", firstTags, ExistingRecordStrategy.DoNotWriteIfFoundByIdAndTypeAndContent);
            result = stream.GetLatestRecordMetadataById(key);
            result.TimestampUtc.MustForTest().BeEqualTo(secondRecordTimestamp);
            result.TypeRepresentationOfObject.WithVersion.MustForTest().BeEqualTo(typeof(string).ToRepresentation());

            stream.PutWithId(key, "goodbye", firstTags, ExistingRecordStrategy.DoNotWriteIfFoundByIdAndTypeAndContent);
            result = stream.GetLatestRecordMetadataById(key);
            result.TimestampUtc.MustForTest().NotBeEqualTo(secondRecordTimestamp);
            result.TypeRepresentationOfObject.WithVersion.MustForTest().BeEqualTo(typeof(string).ToRepresentation());
        }

        [SuppressMessage("Microsoft.Naming", "CA1704:IdentifiersShouldBeSpelledCorrectly", MessageId = "Sprocs", Justification = NaosSuppressBecause.CA1704_IdentifiersShouldBeSpelledCorrectly_SpellingIsCorrectInContextOfTheDomain)]
        [Fact(Skip = "Local testing only.")]
        public void UpdateSprocs()
        {
            var streamName = nameof(this.UpdateSprocs) + Guid.NewGuid().ToStringInvariantPreferred().Substring(0, 5);
            var stream = GetCreatedSqlServerStandardStream(streamName);

            var updateOp = new UpdateStreamStoredProceduresOp(
                RecordTagAssociationManagementStrategy.ExternallyManaged,
                5);
            var result = stream.Execute(updateOp);
            this.testOutputHelper.WriteLine("Version: " + (result.PriorVersion ?? "<null>"));
        }

        [Fact]
        public static void TagCachingTests()
        {
            var streamName = nameof(TagCachingTests) + Guid.NewGuid().ToStringInvariantPreferred().Substring(0, 5);
            var streamOne = GetCreatedSqlServerStandardStream(streamName);
            var sqlServerLocator = GetSqlServerLocator();

            var tagsOne = new List<NamedValue<string>>
                       {
                           new NamedValue<string>("Key", "1" + Guid.NewGuid()),
                       };

            var tagIdsOne = streamOne.GetIdsAddIfNecessaryTag(sqlServerLocator, tagsOne);
            tagIdsOne.MustForTest().NotBeNullNorEmptyEnumerable();

            var tagsBackOne = streamOne.GetTagsByIds(sqlServerLocator, tagIdsOne);
            tagsBackOne.MustForTest().NotBeNullNorEmptyEnumerable();

            // get new tag caching...
            var streamOneAgain = GetCreatedSqlServerStandardStream(streamName);

            var tagsBackOneAgain = streamOneAgain.GetTagsByIds(sqlServerLocator, tagIdsOne);
            tagsBackOneAgain.MustForTest().NotBeNullNorEmptyEnumerable();

            var streamTwo = GetCreatedSqlServerStandardStream(streamName);

            var tagsTwo = new List<NamedValue<string>>
                       {
                           new NamedValue<string>(tagsOne.Single().Name, tagsOne.Single().Value),
                           new NamedValue<string>("Key2", "2" + Guid.NewGuid()),
                       };

            var tagIdsTwo = streamTwo.GetIdsAddIfNecessaryTag(sqlServerLocator, tagsTwo);
            tagIdsTwo.MustForTest().NotBeNullNorEmptyEnumerable();

            var tagsBackTwo = streamTwo.GetTagsByIds(sqlServerLocator, tagIdsTwo);
            tagsBackTwo.MustForTest().NotBeNullNorEmptyEnumerable();
        }

        [Fact]
        public static void PutGetTests()
        {
            var streamName = nameof(PutGetTests) + Guid.NewGuid().ToStringInvariantPreferred().Substring(0, 5);
            var stream = GetCreatedSqlServerStandardStream(streamName);

            var key = stream.Name;
            var firstValue = "Testing again.";
            var secondValue = "Testing again latest.";
            var firstTags = new List<NamedValue<string>>
                            {
                                new NamedValue<string>(nameof(MyObject.Field), firstValue),
                                new NamedValue<string>(nameof(MyObject), secondValue),
                            };

            stream.PutWithId(key, new MyObject(key, firstValue), firstTags);

            var streamUncached = GetCreatedSqlServerStandardStream(streamName);

            var firstTagsFirstOnly = new List<NamedValue<string>>
                                     {
                                         new NamedValue<string>(nameof(MyObject.Field), firstValue),
                                     };

            streamUncached.PutWithId(Guid.NewGuid().ToString().ToUpperInvariant(), new MyObject(key, secondValue), firstTagsFirstOnly);
            var item = streamUncached.GetLatestObjectById<string, MyObject>(key);
            item.Field.MustForTest().BeEqualTo(firstValue);
        }

        [SuppressMessage("Microsoft.Performance", "CA1804:RemoveUnusedLocals", MessageId = "output", Justification = "Showing return value.")]
        [SuppressMessage("Microsoft.Performance", "CA1822:MarkMembersAsStatic", Justification = "Keeping as is in case of future conversion.")]
        [Fact]
        public void TestConfigStreamBuilding()
        {
            var localStreamName = "MyStream";
            var x = new SqlServerStandardStreamConfig(
                localStreamName,
                StreamAccessKinds.Read,
                TimeSpan.FromSeconds(30),
                TimeSpan.FromSeconds(30),
                new SerializerRepresentation(
                    SerializationKind.Bson,
                    typeof(SqlServerBsonSerializationConfiguration).ToRepresentation().RemoveAssemblyVersions()),
                SerializationFormat.String,
                new[]
                {
                    new SqlServerLocator("localhost", "MyDatabase", "user", "password"),
                });
            var serializer = new ObcJsonSerializer(typeof(SqlServerJsonSerializationConfiguration).ToJsonSerializationConfigurationType());
            var output = serializer.SerializeToString(x);

            Config.Precedence = new[]
                                {
                                    "Local",
                                };

            var stream = Config.GetByName<SqlServerStandardStreamConfig>(
                                         localStreamName,
                                         new SerializerRepresentation(
                                             SerializationKind.Json,
                                             typeof(SqlServerJsonSerializationConfiguration).ToRepresentation()),
                                         SerializerFactories.Standard)
                                    .ToStream(SerializerFactories.Standard);

            stream.MustForTest().NotBeNull().And().BeOfType<SqlServerStandardStream>();
        }

        private static SqlServerLocator GetSqlServerLocator()
        {
            var sqlServerLocator = new SqlServerLocator("(local)", DatabaseName, "sa", "Password12!", InstanceName);

            return sqlServerLocator;
        }

        private static SqlServerStandardStream GetCreatedSqlServerStandardStream(
            string streamName,
            TimeSpan? commandTimeout = null,
            RecordTagAssociationManagementStrategy recordTagAssociationManagementStrategy = RecordTagAssociationManagementStrategy.AssociatedDuringPutInSprocInTransaction,
            int? maxConcurrentHandlingCount = null,
            SerializationFormat defaultSerializationFormat = SerializationFormat.Binary)
        {
            var sqlServerLocator = GetSqlServerLocator();
            var resourceLocatorProtocol = new SingleResourceLocatorProtocols(sqlServerLocator);

            var defaultSerializerRepresentation = GetSerializerRepresentation();

            var stream = new SqlServerStandardStream(
                streamName,
                TimeSpan.FromMinutes(1),
                commandTimeout ?? TimeSpan.FromMinutes(3),
                defaultSerializerRepresentation,
                defaultSerializationFormat,
                SerializerFactories.StandardSimplifying,
                resourceLocatorProtocol);

            stream.Execute(new StandardCreateStreamOp(stream.StreamRepresentation, ExistingStreamStrategy.Skip));
            stream.Execute(new UpdateStreamStoredProceduresOp(recordTagAssociationManagementStrategy, maxConcurrentHandlingCount));

            return stream;
        }

        private static SerializerRepresentation GetSerializerRepresentation()
        {
            var configurationTypeRepresentation =
                typeof(DependencyOnlyJsonSerializationConfiguration<SqlServerJsonSerializationConfiguration, TypesToRegisterJsonSerializationConfiguration<MyObject>>).ToRepresentation();

            var result = new SerializerRepresentation(
                SerializationKind.Json,
                configurationTypeRepresentation);

            return result;
        }

        private class MyObject : IHaveId<string>
        {
            public MyObject(
                string id,
                string field)
            {
                this.Id = id;
                this.Field = field;
            }

            public string Id { get; private set; }

            public string Field { get; private set; }
        }
    }
}