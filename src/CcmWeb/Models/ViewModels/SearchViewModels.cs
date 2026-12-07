namespace CcmWeb.Models.ViewModels;

/// <summary>
/// The whole <c>/search</c> page: the keyword the user typed, the groups that had at least one match
/// and, when the input was too short or the database failed, the state to show instead.
/// </summary>
public sealed class GlobalSearchViewModel
{
    public string? Keyword { get; init; }

    /// <summary>The keyword is set but shorter than <c>WorkConstants.Search.MinKeywordLength</c>.</summary>
    public bool TooShort { get; init; }

    public string? ErrorKey { get; init; }

    public IReadOnlyList<GlobalSearchGroup> Groups { get; init; } = [];

    public bool HasKeyword => !string.IsNullOrWhiteSpace(Keyword);

    public bool HasResults => Groups.Count > 0;

    /// <summary>Every match of every group, not only the rows drawn on this page.</summary>
    public int TotalResults => Groups.Sum(group => group.Total);
}

/// <summary>One section of the result page: a title, the rows, and how many matches exist in total.</summary>
public sealed class GlobalSearchGroup
{
    public string Section { get; init; } = string.Empty;

    /// <summary>Resource key of the group heading, e.g. <c>Search_Group_Customer</c>.</summary>
    public string TitleKey { get; init; } = string.Empty;

    /// <summary>Font Awesome class of the group icon (2.2: a status also carries an icon).</summary>
    public string IconClass { get; init; } = "fa-magnifying-glass";

    public int Total { get; init; }

    /// <summary>Where "see all N results" goes; null when every match is already on this page.</summary>
    public string? MoreUrl { get; init; }

    public IReadOnlyList<GlobalSearchResult> Rows { get; init; } = [];
}

/// <summary>One row inside a group. Everything is ready to print; the view only picks a partial.</summary>
public sealed class GlobalSearchResult
{
    public int RefId { get; init; }

    /// <summary>A short label in front of the title (only contracts carry one: "Hop dong #12").</summary>
    public string? RefLabel { get; init; }

    public string Title { get; init; } = string.Empty;

    /// <summary>Customer, assignee and date, already joined; empty parts are dropped.</summary>
    public string Subtitle { get; init; } = string.Empty;

    /// <summary>The coded value from the database, shown through <c>L.Label</c>.</summary>
    public string? Code { get; init; }

    /// <summary>The label group of <see cref="Code"/>: CustomerType, Contract_Status, FeedbackStatus, Care_Status.</summary>
    public string CodeGroup { get; init; } = string.Empty;

    public string BadgeClass { get; init; } = "b-neutral";

    public string Url { get; init; } = string.Empty;
}

/// <summary>The two lines of a quiet state: what happened, and what to try next.</summary>
public sealed record SearchEmptyModel(string Message, string Hint);

