namespace CcmWeb.Helpers;

/// <summary>One entry of the customer portal sidebar.</summary>
/// <param name="TitleKey">Resource key of the label, never a finished title.</param>
public sealed record PortalNavItem(string Key, string TitleKey, string Icon, string Url);

/// <summary>
/// The customer portal menu, in the order of the M09 requirements (GĐ4 item 19). Every tab is
/// read-only for now; the actions (accept/reject, payment proof, send request/feedback, change
/// password) arrive with the rest of GĐ4.
/// </summary>
public static class PortalNavigation
{
    public static readonly IReadOnlyList<PortalNavItem> Items =
    [
        new("overview", "Portal_Nav_Dashboard", "fa-gauge-high", "/portal"),
        new("contracts", "Portal_Nav_Contracts", "fa-file-contract", "/portal/contracts"),
        new("requests", "Portal_Nav_Requests", "fa-headset", "/portal/requests"),
        new("care", "Portal_Nav_Care", "fa-heart", "/portal/care"),
        new("surveys", "Portal_Nav_Surveys", "fa-star-half-stroke", "/portal/surveys"),
        new("chat", "Portal_Nav_Chat", "fa-comment-dots", "/portal/chat"),
        new("feedbacks", "Portal_Nav_Feedbacks", "fa-comments", "/portal/feedbacks"),
        new("profile", "Portal_Nav_Profile", "fa-user", "/portal/profile")
    ];

    /// <summary>True when the entry points at the page being shown ("/portal" matches itself only).</summary>
    public static bool IsCurrent(PortalNavItem item, string? currentPath)
    {
        var url = (item.Url).TrimEnd('/');
        var path = (currentPath ?? string.Empty).TrimEnd('/');

        return string.Equals(url, path, StringComparison.OrdinalIgnoreCase)
            || (url != "/portal" && path.StartsWith(url + "/", StringComparison.OrdinalIgnoreCase));
    }
}
