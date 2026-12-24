namespace WebParfum.ViewModels;

public class FollowListViewModel
{
    public string Username { get; set; } = "";
    public bool IsOwnProfile { get; set; }
    public bool ShowFollowers { get; set; }
    public int FollowersCount { get; set; }
    public int FollowingCount { get; set; }
    public List<UserSearchResult> Users { get; set; } = [];
}
