using System;
using Bastion.Domain.Friends;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Bastion.Server.Adapters.Persistence.Configurations;

public sealed class FriendRequestConfiguration : IEntityTypeConfiguration<FriendRequest>
{
    private const string DeleteProcedureName = "usp_FriendRequest_Delete";

    public void Configure(EntityTypeBuilder<FriendRequest> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(nameof(FriendRequest));
        builder.HasKey(request => new { request.RequesterId, request.RecipientId });
        builder.DeleteUsingStoredProcedure(DeleteProcedureName, MapDeleteProcedure);
    }

    private static void MapDeleteProcedure(StoredProcedureBuilder<FriendRequest> procedure)
    {
        procedure.HasOriginalValueParameter(
            request => request.RequesterId,
            parameter => parameter.HasName(nameof(FriendRequest.RequesterId)));
        procedure.HasOriginalValueParameter(
            request => request.RecipientId,
            parameter => parameter.HasName(nameof(FriendRequest.RecipientId)));
        procedure.HasRowsAffectedReturnValue();
    }
}
