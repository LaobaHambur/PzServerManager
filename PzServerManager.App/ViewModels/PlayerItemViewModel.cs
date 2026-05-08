using System.Collections.Generic;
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
        IsBanned = record.IsBanned;
        IsFromWhitelist = record.IsFromWhitelist;
        IsFromWorldSave = record.IsFromWorldSave;
        IsRuntimeDiscovered = record.IsRuntimeDiscovered;
    }

    public string UserName { get; }

    public bool IsBanned { get; }

    public bool IsFromWhitelist { get; }

    public bool IsFromWorldSave { get; }

    public bool IsRuntimeDiscovered { get; }

    public bool IsOnline
    {
        get => _isOnline;
        set
        {
            if (SetProperty(ref _isOnline, value))
            {
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(StatusBadgeText));
                OnPropertyChanged(nameof(StatusDetailText));
                OnPropertyChanged(nameof(RelativeLastSeenText));
                OnPropertyChanged(nameof(TaglineText));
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
                OnPropertyChanged(nameof(TaglineText));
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
                OnPropertyChanged(nameof(RelativeLastSeenText));
                OnPropertyChanged(nameof(StatusDetailText));
            }
        }
    }

    public string Note
    {
        get => _note;
        set
        {
            if (SetProperty(ref _note, value))
            {
                OnPropertyChanged(nameof(ListDescriptionText));
                OnPropertyChanged(nameof(DetailNoteText));
            }
        }
    }

    public string StatusText => IsOnline ? "在线" : "离线";

    public string StatusBadgeText => IsOnline ? "ACTIVE" : "OFFLINE";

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

    public string RelativeLastSeenText
    {
        get
        {
            if (IsOnline)
            {
                return "当前在线";
            }

            if (LastSeenAt is null)
            {
                return "暂无在线记录";
            }

            var elapsed = DateTime.Now - LastSeenAt.Value;
            if (elapsed.TotalMinutes < 1)
            {
                return "刚刚离线";
            }

            if (elapsed.TotalHours < 1)
            {
                return $"{Math.Max(1, (int)Math.Floor(elapsed.TotalMinutes))} 分钟前";
            }

            if (elapsed.TotalDays < 1)
            {
                return $"{Math.Max(1, (int)Math.Floor(elapsed.TotalHours))} 小时前";
            }

            if (elapsed.TotalDays < 30)
            {
                return $"{Math.Max(1, (int)Math.Floor(elapsed.TotalDays))} 天前";
            }

            return LastSeenAt.Value.ToString("yyyy-MM-dd");
        }
    }

    public string DataSourceText
    {
        get
        {
            var parts = new List<string>(3);
            if (IsFromWhitelist)
            {
                parts.Add("白名单");
            }

            if (IsFromWorldSave)
            {
                parts.Add("世界存档");
            }

            if (IsRuntimeDiscovered)
            {
                parts.Add("实时发现");
            }

            return parts.Count == 0 ? "未知来源" : string.Join(" / ", parts);
        }
    }

    public string AccountStateText => IsBanned ? "已封禁" : "正常";

    public string StatusDetailText => IsOnline ? "当前正在服务器中活动" : RelativeLastSeenText;

    public string TaglineText => $"{AccessLevelText} · {DataSourceText}";

    public string ListDescriptionText =>
        string.IsNullOrWhiteSpace(Note)
            ? $"{DataSourceText} · {AccountStateText}"
            : Note;

    public string DetailNoteText =>
        string.IsNullOrWhiteSpace(Note)
            ? "该玩家暂无额外备注。"
            : Note;

    public string DisplayInitial
    {
        get
        {
            if (string.IsNullOrWhiteSpace(UserName))
            {
                return "?";
            }

            return UserName[..1].ToUpperInvariant();
        }
    }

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
