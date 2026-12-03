// --------------------------------------------------------------------------------------------------------------------
// <copyright file="SqlServerStandardStream.StandardPruneStreamOp.cs" company="Naos Project">
//    Copyright (c) Naos Project 2019. All rights reserved.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Naos.SqlServer.Protocol.Client
{
    using System;
    using Naos.Database.Domain;
    using OBeautifulCode.Assertion.Recipes;

    public partial class SqlServerStandardStream
    {
        /// <inheritdoc />
        public override void Execute(
            StandardPruneStreamOp operation)
        {
            operation.MustForArg(nameof(operation)).NotBeNull();

            throw new NotImplementedException();
        }
    }
}
