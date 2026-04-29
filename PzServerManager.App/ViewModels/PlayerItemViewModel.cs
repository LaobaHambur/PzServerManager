using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;

namespace PzServerManager.App.ViewModels;

public sealed class PlayerItemViewModel : ViewModelBase
{
    private bool _isOnline;
    private PlayerAccessLevel _accessLevel;
    private DateTime? _lastSeenAt;
    private string _note;

    public PlayerItemViewModel(PlayerRecord record)
    {
        UserName = record.UserName;
        _isOnline = record.IsOnline;
        _accessLevel = record.AccessLevel;
        _lastSeenAt = record.LastSeenAt;
        _note = record.Note;
    }

    public string UserName { get; }

    public bool IsOnline
    {
        get => _isOnline;
        set
        {
            if (SetProperty(ref _isOnline, value))
            {
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public PlayerAccessLevel AccessLevel
    {
        get => _accessLevel;
        set
        {
            if (SetProperty(ref _accessLevel, value))
            {
                OnPropertyChanged(nameof(AccessLevelText));
            }
        }
    }

    public DateTime? LastSeenAt
    {
        get => _lastSeenAt;
        set
        {
            if (SetProperty(ref _lastSeenAt, value))
            {
                OnPropertyChanged(nameof(LastSeenText));
            }
        }
    }

    public string Note
    {
        get => _note;
        set => SetProperty(ref _note, value);
    }

    public string StatusText => IsOnline ? "在线" : "离线";

    public string AccessLevelText => AccessLevel switch
    {
        PlayerAccessLevel.Admin => "管理员",
        PlayerAccessLevel.Moderator => "版主",
        PlayerAccessLevel.Overseer => "监督员",
        PlayerAccessLevel.GM => "GM",
        PlayerAccessLevel.Observer => "观察者",
        _ => "普通玩家"
    };

    public string LastSeenText => LastSeenAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "暂无记录";

    public void MarkOnline()
    {
        IsOnline = true;
        LastSeenAt = DateTime.Now;
    }

    public void MarkOffline(DateTime timestamp)
    {
        IsOnline = false;
        LastSeenAt = timestamp;
    }
}
