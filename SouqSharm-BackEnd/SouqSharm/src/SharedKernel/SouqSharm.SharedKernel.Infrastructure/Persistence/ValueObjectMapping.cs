using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.SharedKernel.Infrastructure.Persistence;

/// <summary>
/// Shared value objects as columns of their owner (EF Core complex properties, no identity, no extra table):
/// <see cref="Money"/> → {name}_amount + {name}_currency; <see cref="Approval"/> → {name}_state, {name}_submitted_at_utc
/// and the last review columns.
/// </summary>
public static class ValueObjectMapping
{
    /// <summary>Maps a Money property; optional when the property is nullable (Money?).</summary>
    public static void MapMoney<TEntity>(this EntityTypeBuilder<TEntity> builder, Expression<Func<TEntity, Money?>> property)
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        var money = builder.ComplexProperty(property);
        money.Property(m => m!.Amount);
        money.Property(m => m!.Currency);
    }

    public static ComplexPropertyBuilder<Approval> MapApproval<TEntity>(this EntityTypeBuilder<TEntity> builder, Expression<Func<TEntity, Approval?>> property)
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        var approval = builder.ComplexProperty(property);
        approval.Property(a => a.State).HasConversion<string>().HasMaxLength(20);
        approval.Property(a => a.SubmittedAtUtc);
        approval.Ignore(a => a.IsPending);
        approval.Ignore(a => a.IsApproved);

        var review = approval.ComplexProperty(a => a.LastReview!);
        review.Property(r => r.Decision).HasConversion<string>().HasMaxLength(20);
        review.Property(r => r.ReviewerId);
        review.Property(r => r.AtUtc);
        review.Property(r => r.Reason).HasMaxLength(ApprovalReview.MaxReasonLength);
        return approval;
    }
}
