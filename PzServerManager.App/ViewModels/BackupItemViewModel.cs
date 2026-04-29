using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;

namespace PzServerManager.App.ViewModels;

public sealed class BackupItemViewModel : ViewModelBase
{
    private bool _isMarkedForDeletion;

    public BackupItemViewModel(BackupInspectionResult inspection)
    {
        Record = inspection.Record;
        Validation = inspection.Validation;
    }

    public BackupRecord Record { get; }

    public BackupValidationResult Validation { get; }

    public bool IsMarkedForDeletion
    {
        get => _isMarkedForDeletion;
        set => SetProperty(ref _isMarkedForDeletion, value);
    }

    public string Name => Record.Name;

    public BackupType Type => Record.Type;

    public DateTime CreatedAt => Record.CreatedAt;

    public string SizeText => Record.SizeText;

    public string Note => Record.Note;

    public string DirectoryPath => Record.DirectoryPath;

    public string ServerName => Record.ServerName;

    public string SourceCacheDirectory => Record.SourceCacheDirectory;

    public string ServerDirectoryPath => Record.ServerDirectoryPath;

    public string WorldDirectoryPath => Record.WorldDirectoryPath;

    public string DbDirectoryPath => Record.DbDirectoryPath;

    public string StatusText => Validation.StatusText;

    public string ValidationDetail => Validation.Detail;

    public bool CanRestore => Validation.CanRestore;

    public bool ServerDirectoryExists => Validation.ServerDirectoryExists;

    public bool WorldDirectoryExists => Validation.WorldDirectoryExists;

    public bool DbDirectoryExists => Validation.DbDirectoryExists;
}
