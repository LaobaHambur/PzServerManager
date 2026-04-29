namespace PzServerManager.Core.Models.Enums;

public enum BackupValidationStatus
{
    Healthy,
    DirectoryMissing,
    MetadataMissing,
    MetadataInvalid,
    ServerNameMismatch,
    ServerDirectoryMissing,
    WorldDirectoryMissing,
    DbDirectoryMissing
}