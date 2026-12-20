namespace HouseFlow.Web.Components;

/// <summary>
/// Named sizes of a <see cref="Skeleton"/> standing for one value that comes from the API (C6, specs/ux README):
/// width and height of the real value, so nothing shifts when it arrives.
/// </summary>
public enum SkeletonSize
{
    /// <summary>Status badge / pill (« En retard », « À renseigner »…): 5 rem × 24 px, fully rounded.</summary>
    Badge,

    /// <summary>Due date / « dans n j » / « en retard de n j »: 4 rem × 15 px line.</summary>
    Days,

    /// <summary>Fraction « x/y à jour »: 3 rem × 13 px line.</summary>
    Fraction,

    /// <summary>Section title with a count (« À renseigner (n) »): 8 rem × 13 px label line.</summary>
    SectionTitle,
}

public static class SkeletonSizes
{
    public static (string Width, string Height, bool Pill) Of(SkeletonSize size) => size switch
    {
        SkeletonSize.Badge => ("5rem", "1.5rem", true),
        SkeletonSize.Days => ("4rem", "0.9375rem", false),
        SkeletonSize.Fraction => ("3rem", "0.8125rem", false),
        SkeletonSize.SectionTitle => ("8rem", "0.8125rem", false),
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, null),
    };
}
