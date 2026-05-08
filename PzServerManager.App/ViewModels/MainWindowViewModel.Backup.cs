using PzServerManager.Core.Models;
using PzServerManager.Core.Models.Enums;

namespace PzServerManager.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private void CreateManualBackup()
    {
        _ = CreateManualBackupAsync();
    }

    private async Task CreateManualBackupAsync()
    {
        try
        {
            _isBackupBusy = true;
            RaiseBackupCommandCanExecuteChanged();

            var note = string.IsNullOrWhiteSpace(ManualBackupNoteInput)
                ? "手动创建备份"
                : ManualBackupNoteInput.Trim();

            BackupStatusMessage = "正在创建手动备份...";
            if (!await PrepareBackupSaveAsync("手动备份"))
            {
                return;
            }

            BackupProgressMessage = "正在复制服务器配置与世界存档...";
            var result = await _backupService.CreateBackupAsync(Profile, BackupType.Manual, note);

            foreach (var log in result.Logs)
            {
                AppendBackupLog(log);
            }

            await ApplyBackupRetentionPolicyAsync(result.Record.DirectoryPath);
            RefreshBackupList();
            SelectedBackup = RecentBackups.FirstOrDefault(item => item.Record.Name == result.Record.Name) ?? RecentBackups.FirstOrDefault();
            BackupStatusMessage = $"备份创建完成：{result.Record.Name}";
            RuntimeSnapshot = CloneRuntimeSnapshot(snapshot => snapshot.LastBackupAt = result.Record.CreatedAt);

            ManualBackupNoteInput = string.Empty;
            BackupProgressMessage = "手动备份已完成。";
            AppendConsoleLine($"INFO: 已创建手动备份：{result.Record.Name}");
        }
        catch (Exception ex)
        {
            BackupStatusMessage = $"创建备份失败：{ex.Message}";
            BackupProgressMessage = "手动备份失败。";
            AppendBackupLog("错误", "备份", BackupStatusMessage);
        }
        finally
        {
            _isBackupBusy = false;
            RaiseBackupCommandCanExecuteChanged();
        }
    }

    private void RestoreSelectedBackup()
    {
        _ = RestoreSelectedBackupAsync();
    }

    private async Task RestoreSelectedBackupAsync()
    {
        if (SelectedBackup is null)
        {
            BackupStatusMessage = "请先选择一个备份。";
            return;
        }

        if (!CanRestoreSelectedBackup)
        {
            BackupStatusMessage = "当前状态不允许回档。请先停止服务器。";
            return;
        }

        var selectedInspection = _backupService.InspectBackups(Profile)
            .FirstOrDefault(inspection => inspection.Record.DirectoryPath.Equals(SelectedBackup.DirectoryPath, StringComparison.OrdinalIgnoreCase));
        if (selectedInspection is null || !selectedInspection.Validation.CanRestore)
        {
            BackupStatusMessage = "当前备份校验未通过，无法回档。";
            BackupProgressMessage = selectedInspection?.Validation.Detail ?? "未找到目标备份目录。";
            RefreshBackupList();
            return;
        }

        var selectedRecord = selectedInspection.Record;
        var message = $"确认回档到备份 {SelectedBackup.Name} 吗？\n回档前会自动创建安全备份，并覆盖当前世界数据。";
        if (!ConfirmAction("确认回档", message))
        {
            return;
        }

        try
        {
            _isBackupBusy = true;
            RaiseBackupCommandCanExecuteChanged();

            BackupStatusMessage = $"正在回档到：{SelectedBackup.Name}";
            BackupProgressMessage = "正在执行安全校验并准备恢复数据...";
            var logs = await _backupService.RestoreBackupAsync(Profile, selectedRecord, _settings.BackupBeforeRestore);

            foreach (var log in logs)
            {
                AppendBackupLog(log);
            }

            await ApplyBackupRetentionPolicyAsync(selectedRecord.DirectoryPath);
            RefreshBackupList();
            BackupStatusMessage = $"回档完成：{SelectedBackup.Name}";
            RuntimeSnapshot = CloneRuntimeSnapshot(snapshot => snapshot.LastBackupAt = DateTime.Now);

            BackupProgressMessage = "回档数据恢复完成。";
            AppendConsoleLine($"INFO: 已完成回档：{SelectedBackup.Name}");

            if (StartServerAfterRestore)
            {
                BackupProgressMessage = "回档完成，正在自动启动服务器...";
                AppendBackupLog("信息", "回档", "回档完成，已开始自动启动服务器。");
                await StartServerAsync();
                BackupProgressMessage = "回档完成，已执行自动启动流程。";
            }
        }
        catch (Exception ex)
        {
            BackupStatusMessage = $"回档失败：{ex.Message}";
            BackupProgressMessage = "回档失败。";
            AppendBackupLog("错误", "回档", BackupStatusMessage);
        }
        finally
        {
            _isBackupBusy = false;
            RaiseBackupCommandCanExecuteChanged();
        }
    }

    private async Task ApplyBackupRetentionPolicyAsync(string keepDirectoryPath)
    {
        if (!TryGetBackupRetentionCount(out var retentionCount))
        {
            AppendBackupLog("警告", "备份清理", "备份保留数量无效，已跳过自动清理。");
            return;
        }

        try
        {
            BackupProgressMessage = "正在清理超过保留数量的旧备份...";
            var cleanupLogs = await _backupService.CleanupBackupsAsync(Profile, retentionCount, keepDirectoryPath);
            foreach (var log in cleanupLogs)
            {
                AppendBackupLog(log);
            }
        }
        catch (Exception ex)
        {
            AppendBackupLog("警告", "备份清理", $"自动清理失败：{ex.Message}");
        }
    }

    private void ConfigureScheduledBackupTimer()
    {
        _scheduledBackupTimer.Stop();

        if (!EnableScheduledBackup)
        {
            ScheduledBackupStatusText = "计划自动备份未启用。";
            return;
        }

        if (!TryGetScheduledBackupIntervalMinutes(out var intervalMinutes))
        {
            ScheduledBackupStatusText = "计划备份间隔必须是大于等于 1 的整数分钟。";
            return;
        }

        _scheduledBackupTimer.Interval = TimeSpan.FromMinutes(intervalMinutes);
        _scheduledBackupTimer.Start();
        ScheduledBackupStatusText = $"已启用，每 {intervalMinutes} 分钟自动备份一次。";
    }

    private async void OnScheduledBackupTimerTick(object? sender, EventArgs e)
    {
        _scheduledBackupTimer.Stop();

        try
        {
            await RunScheduledBackupAsync();
        }
        finally
        {
            ConfigureScheduledBackupTimer();
        }
    }

    private async Task RunScheduledBackupAsync()
    {
        if (!EnableScheduledBackup)
        {
            return;
        }

        if (!TryGetScheduledBackupIntervalMinutes(out _))
        {
            AppendBackupLog("警告", "计划备份", "计划备份间隔无效，已跳过本轮自动备份。");
            return;
        }

        if (_isBackupBusy || _isScheduledBackupRunning)
        {
            AppendBackupLog("信息", "计划备份", "当前存在备份或回档操作，已跳过本轮自动备份。");
            ScheduledBackupStatusText = "本轮计划备份因忙碌状态被跳过。";
            return;
        }

        try
        {
            _isBackupBusy = true;
            _isScheduledBackupRunning = true;
            RaiseBackupCommandCanExecuteChanged();

            BackupStatusMessage = "正在执行计划自动备份...";
            ScheduledBackupStatusText = "计划自动备份执行中。";

            if (!await PrepareBackupSaveAsync("计划备份"))
            {
                return;
            }

            BackupProgressMessage = "正在复制服务器配置与世界存档...";
            var result = await _backupService.CreateBackupAsync(Profile, BackupType.Scheduled, "计划自动备份");
            foreach (var log in result.Logs)
            {
                AppendBackupLog(log);
            }

            await ApplyBackupRetentionPolicyAsync(result.Record.DirectoryPath);
            RefreshBackupList();
            SelectedBackup = RecentBackups.FirstOrDefault(item => item.Record.Name == result.Record.Name) ?? RecentBackups.FirstOrDefault();
            BackupStatusMessage = $"计划自动备份完成：{result.Record.Name}";
            RuntimeSnapshot = CloneRuntimeSnapshot(snapshot => snapshot.LastBackupAt = result.Record.CreatedAt);

            BackupProgressMessage = "计划自动备份已完成。";
            AppendConsoleLine($"INFO: 已创建计划自动备份：{result.Record.Name}");
        }
        catch (Exception ex)
        {
            BackupStatusMessage = $"计划自动备份失败：{ex.Message}";
            BackupProgressMessage = "计划自动备份失败。";
            AppendBackupLog("错误", "计划备份", BackupStatusMessage);
        }
        finally
        {
            _isScheduledBackupRunning = false;
            _isBackupBusy = false;
            RaiseBackupCommandCanExecuteChanged();
        }
    }

    private async Task<bool> PrepareBackupSaveAsync(string operationName)
    {
        if (!SaveWorldBeforeScheduledBackup)
        {
            AppendBackupLog("信息", operationName, "未启用备份前保存世界，直接开始备份。");
            return true;
        }

        if (RuntimeSnapshot.Status is not ServerStatus.Running)
        {
            AppendBackupLog("信息", operationName, "服务器未处于运行状态，跳过 save 指令并直接备份。");
            return true;
        }

        if (!TryGetScheduledBackupSaveMaxWaitSeconds(out var maxWaitSeconds))
        {
            AppendBackupLog("警告", operationName, "保存完成日志最大等待时间无效，已中止本轮备份。");
            ScheduledBackupStatusText = "保存完成日志最大等待时间无效，本轮备份已中止。";
            return false;
        }

        if (!TryGetScheduledBackupSaveCompletionKeywords(out var keywords))
        {
            AppendBackupLog("警告", operationName, "保存完成日志关键字为空，已中止本轮备份。");
            ScheduledBackupStatusText = "保存完成日志关键字为空，本轮备份已中止。";
            return false;
        }

        _activeScheduledBackupSaveCompletionKeywords = keywords;
        _scheduledBackupSaveCompletionSource = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            BackupProgressMessage = "正在向服务器发送 save 指令...";
            ScheduledBackupStatusText = "已发送 save，正在等待保存完成日志。";
            AppendBackupLog("信息", operationName, "备份前正在发送 save 指令。");
            await _serverProcessService.SendCommandAsync("save");

            var timeoutTask = Task.Delay(TimeSpan.FromSeconds(maxWaitSeconds));
            var completedTask = await Task.WhenAny(_scheduledBackupSaveCompletionSource.Task, timeoutTask);
            if (completedTask != _scheduledBackupSaveCompletionSource.Task)
            {
                AppendBackupLog("警告", operationName, $"等待 {maxWaitSeconds} 秒后仍未识别保存完成日志，已中止本轮备份。");
                BackupProgressMessage = "未识别保存完成日志，备份已中止。";
                ScheduledBackupStatusText = "未识别保存完成日志，本轮备份已中止。";
                return false;
            }

            var matchedLine = await _scheduledBackupSaveCompletionSource.Task;
            AppendBackupLog("信息", operationName, $"已识别保存完成日志：{matchedLine}");
            BackupProgressMessage = "已识别保存完成日志，开始创建备份。";
            ScheduledBackupStatusText = "保存完成，正在创建备份。";
            return true;
        }
        catch (Exception ex)
        {
            AppendBackupLog("错误", operationName, $"备份前 save 指令处理失败：{ex.Message}");
            BackupProgressMessage = "备份前保存世界失败。";
            ScheduledBackupStatusText = "备份前保存世界失败，本轮备份已中止。";
            return false;
        }
        finally
        {
            _scheduledBackupSaveCompletionSource = null;
            _activeScheduledBackupSaveCompletionKeywords = [];
        }
    }

    private void OpenBackupRootFolder()
    {
        OpenFolderPath(GetBackupRootDirectory(), "备份根目录");
    }

    private void OpenSelectedBackupFolder()
    {
        if (SelectedBackup is null)
        {
            BackupStatusMessage = "请先选择一个备份。";
            return;
        }

        OpenFolderPath(SelectedBackup.DirectoryPath, "备份目录");
    }

    private void DeleteSelectedBackup()
    {
        _ = DeleteSelectedBackupAsync();
    }

    private async Task DeleteSelectedBackupAsync()
    {
        if (SelectedBackup is null)
        {
            BackupStatusMessage = "请先选择一个备份。";
            return;
        }

        if (!CanDeleteSelectedBackup)
        {
            BackupStatusMessage = "当前状态不允许删除备份。";
            return;
        }

        var backupToDelete = SelectedBackup;
        var backupRecord = backupToDelete.Record;
        var message = $"确认删除备份 {backupToDelete.Name} 吗？\n目录：{backupToDelete.DirectoryPath}\n删除后不能从管理工具内恢复。";
        if (!ConfirmAction("删除备份", message))
        {
            return;
        }

        try
        {
            _isBackupBusy = true;
            RaiseBackupCommandCanExecuteChanged();

            BackupStatusMessage = $"正在删除备份：{backupToDelete.Name}";
            BackupProgressMessage = "正在校验备份目录并删除文件...";
            var logs = await _backupService.DeleteBackupAsync(Profile, backupRecord);
            foreach (var log in logs)
            {
                AppendBackupLog(log);
            }

            RefreshBackupList();
            BackupStatusMessage = $"备份已删除：{backupToDelete.Name}";
            BackupProgressMessage = "备份删除完成。";
            AppendConsoleLine($"INFO: 已删除备份：{backupToDelete.Name}");
        }
        catch (Exception ex)
        {
            BackupStatusMessage = $"删除备份失败：{ex.Message}";
            BackupProgressMessage = "备份删除失败。";
            AppendBackupLog("错误", "删除备份", BackupStatusMessage);
        }
        finally
        {
            _isBackupBusy = false;
            RaiseBackupCommandCanExecuteChanged();
        }
    }

    private void DeleteMarkedBackups()
    {
        _ = DeleteMarkedBackupsAsync();
    }

    private async Task DeleteMarkedBackupsAsync()
    {
        var backupsToDelete = RecentBackups
            .Where(item => item.IsMarkedForDeletion)
            .ToList();
        if (backupsToDelete.Count == 0)
        {
            BackupStatusMessage = "请先勾选要删除的备份。";
            return;
        }

        if (!CanDeleteMarkedBackups)
        {
            BackupStatusMessage = "当前状态不允许批量删除备份。";
            return;
        }

        var previewNames = string.Join("\n", backupsToDelete.Take(5).Select(item => item.Name));
        var moreText = backupsToDelete.Count > 5 ? $"\n其余 {backupsToDelete.Count - 5} 个备份不再展开显示。" : string.Empty;
        var message = $"确认删除已勾选的 {backupsToDelete.Count} 个备份吗？\n{previewNames}{moreText}\n删除后不能从管理工具内恢复。";
        if (!ConfirmAction("批量删除备份", message))
        {
            return;
        }

        try
        {
            _isBackupBusy = true;
            RaiseBackupCommandCanExecuteChanged();

            BackupStatusMessage = $"正在批量删除 {backupsToDelete.Count} 个备份...";
            BackupProgressMessage = "正在逐个校验备份目录并删除文件...";
            var successCount = 0;
            foreach (var backup in backupsToDelete)
            {
                try
                {
                    var logs = await _backupService.DeleteBackupAsync(Profile, backup.Record);
                    foreach (var log in logs)
                    {
                        AppendBackupLog(log);
                    }

                    successCount++;
                }
                catch (Exception ex)
                {
                    AppendBackupLog("错误", "批量删除", $"删除失败：{backup.Name}，原因：{ex.Message}");
                }
            }

            RefreshBackupList();
            BackupStatusMessage = $"批量删除完成：成功 {successCount} 个，失败 {backupsToDelete.Count - successCount} 个。";
            BackupProgressMessage = "批量删除备份完成。";
            AppendConsoleLine($"INFO: 已批量删除备份，成功 {successCount} 个。");
        }
        finally
        {
            _isBackupBusy = false;
            RaiseBackupCommandCanExecuteChanged();
        }
    }

    private bool FilterBackup(object obj)
    {
        if (obj is not BackupItemViewModel backup)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(_backupSearchText))
        {
            return true;
        }

        var search = _backupSearchText.Trim();
        return backup.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
               backup.Note.Contains(search, StringComparison.OrdinalIgnoreCase) ||
               backup.Type.ToString().Contains(search, StringComparison.OrdinalIgnoreCase);
    }
}
