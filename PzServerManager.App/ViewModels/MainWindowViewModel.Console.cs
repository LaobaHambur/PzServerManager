using System.Windows;
using PzServerManager.Core.Configs;
using PzServerManager.Core.Models;
using PzServerManager.App.Views.Dialogs;

namespace PzServerManager.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private void SendQuickCommand(object? parameter)
    {
        if (parameter is not string command || string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        var resolvedCommand = ResolveQuickCommandTemplate(command.Trim());
        if (string.IsNullOrWhiteSpace(resolvedCommand))
        {
            return;
        }

        SendConsoleCommand(resolvedCommand);
    }

    private string? ResolveQuickCommandTemplate(string command)
    {
        var parameterNames = QuickCommandParameterRegex
            .Matches(command)
            .Select(match => match.Groups["name"].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (parameterNames.Count == 0)
        {
            return command;
        }

        var suggestedValues = BuildQuickCommandParameterSuggestions(parameterNames);
        var defaultValues = BuildQuickCommandParameterDefaults(parameterNames, suggestedValues);
        var dialog = new QuickCommandParameterDialog(command, parameterNames, suggestedValues, defaultValues)
        {
            Owner = Application.Current.MainWindow
        };

        if (dialog.ShowDialog() != true)
        {
            return null;
        }

        var values = dialog.Values;
        return QuickCommandParameterRegex.Replace(command, match =>
        {
            var parameterName = match.Groups["name"].Value;
            return values.TryGetValue(parameterName, out var value)
                ? value
                : match.Value;
        });
    }

    private IReadOnlyDictionary<string, IReadOnlyList<string>> BuildQuickCommandParameterSuggestions(IEnumerable<string> parameterNames)
    {
        var onlinePlayerNames = Players
            .Where(player => player.IsOnline)
            .Select(player => player.UserName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(playerName => playerName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var suggestions = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var parameterName in parameterNames)
        {
            if (IsPlayerParameter(parameterName))
            {
                suggestions[parameterName] = onlinePlayerNames;
            }
        }

        return suggestions;
    }

    private IReadOnlyDictionary<string, string> BuildQuickCommandParameterDefaults(
        IEnumerable<string> parameterNames,
        IReadOnlyDictionary<string, IReadOnlyList<string>> suggestedValues)
    {
        var defaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var parameterName in parameterNames)
        {
            if (!suggestedValues.TryGetValue(parameterName, out var values) || values.Count == 0)
            {
                continue;
            }

            if (parameterName.Equals("target", StringComparison.OrdinalIgnoreCase))
            {
                var targetName = SelectedPlayer is null
                    ? values.First()
                    : values.FirstOrDefault(value => !value.Equals(SelectedPlayer.UserName, StringComparison.OrdinalIgnoreCase));
                defaults[parameterName] = targetName ?? values.First();
                continue;
            }

            if (SelectedPlayer is not null &&
                values.Any(value => value.Equals(SelectedPlayer.UserName, StringComparison.OrdinalIgnoreCase)))
            {
                defaults[parameterName] = SelectedPlayer.UserName;
            }
            else
            {
                defaults[parameterName] = values.First();
            }
        }

        return defaults;
    }

    private static bool IsPlayerParameter(string parameterName)
    {
        return parameterName.Equals("player", StringComparison.OrdinalIgnoreCase) ||
               parameterName.Equals("target", StringComparison.OrdinalIgnoreCase) ||
               parameterName.Equals("user", StringComparison.OrdinalIgnoreCase) ||
               parameterName.Equals("username", StringComparison.OrdinalIgnoreCase);
    }

    private void SendConsoleCommand(object? parameter)
    {
        var command = parameter as string;
        if (string.IsNullOrWhiteSpace(command))
        {
            command = ConsoleCommandText;
        }

        if (string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        var trimmedCommand = command.Trim();
        RecordConsoleCommandHistory(trimmedCommand);

        if (trimmedCommand.Equals("players", StringComparison.OrdinalIgnoreCase))
        {
            BeginPlayerRefreshCapture();
        }

        _ = _serverProcessService.SendCommandAsync(trimmedCommand);

        if (parameter is null)
        {
            ConsoleCommandText = string.Empty;
        }
    }

    private void RecordConsoleCommandHistory(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        var trimmedCommand = command.Trim();
        if (_consoleCommandHistory.Count > 0 &&
            string.Equals(_consoleCommandHistory[^1], trimmedCommand, StringComparison.Ordinal))
        {
            ResetConsoleCommandHistoryNavigation();
            return;
        }

        _consoleCommandHistory.RemoveAll(item => string.Equals(item, trimmedCommand, StringComparison.Ordinal));
        _consoleCommandHistory.Add(trimmedCommand);

        var limit = _settings.ConsoleCommandHistoryLimit <= 0
            ? 50
            : _settings.ConsoleCommandHistoryLimit;
        while (_consoleCommandHistory.Count > limit)
        {
            _consoleCommandHistory.RemoveAt(0);
        }

        _settings.ConsoleCommandHistory = [.. _consoleCommandHistory];
        _settings.ConsoleCommandHistoryLimit = limit;
        _appSettingsService.Save(_settings);
        ResetConsoleCommandHistoryNavigation();
    }

    private void ApplyConsoleCommandHistoryText(string command)
    {
        _isApplyingConsoleCommandHistory = true;
        try
        {
            ConsoleCommandText = command;
        }
        finally
        {
            _isApplyingConsoleCommandHistory = false;
        }
    }

    private void ResetConsoleCommandHistoryNavigation()
    {
        _consoleCommandHistoryIndex = -1;
        _consoleCommandDraft = string.Empty;
    }

    private void SaveQuickCommand()
    {
        var commandText = QuickCommandTextInput.Trim();
        if (string.IsNullOrWhiteSpace(commandText))
        {
            return;
        }

        var quickCommand = new ConsoleQuickCommand
        {
            DisplayName = QuickCommandNameInput.Trim(),
            CommandText = commandText
        };

        if (_editingQuickCommand is null)
        {
            ConsoleQuickCommands.Add(quickCommand);
            QuickCommandStatusMessage = $"已新增快捷命令：{quickCommand.DisplayText}";
        }
        else
        {
            var index = ConsoleQuickCommands.IndexOf(_editingQuickCommand);
            if (index >= 0)
            {
                ConsoleQuickCommands[index] = quickCommand;
                QuickCommandStatusMessage = $"已保存快捷命令：{quickCommand.DisplayText}";
            }
            else
            {
                ConsoleQuickCommands.Add(quickCommand);
                QuickCommandStatusMessage = $"原命令不存在，已按新增保存：{quickCommand.DisplayText}";
            }
        }

        PersistQuickCommands();
        ClearQuickCommandEditor(clearStatus: false);
    }

    private void EditQuickCommand(object? parameter)
    {
        if (parameter is not ConsoleQuickCommand quickCommand)
        {
            return;
        }

        _editingQuickCommand = quickCommand;
        QuickCommandNameInput = quickCommand.DisplayName;
        QuickCommandTextInput = quickCommand.CommandText;
        QuickCommandStatusMessage = $"正在编辑快捷命令：{quickCommand.DisplayText}";
        OnPropertyChanged(nameof(QuickCommandSaveButtonText));
    }

    private void DeleteQuickCommand(object? parameter)
    {
        if (parameter is not ConsoleQuickCommand quickCommand)
        {
            return;
        }

        if (!ConfirmAction("删除快捷命令", $"确定要删除快捷命令\"{quickCommand.DisplayText}\"吗？\n\n该操作会立即保存到本地配置。"))
        {
            return;
        }

        var removed = ConsoleQuickCommands.Remove(quickCommand);
        if (!removed)
        {
            return;
        }

        if (ReferenceEquals(_editingQuickCommand, quickCommand))
        {
            ClearQuickCommandEditor(clearStatus: false);
        }

        PersistQuickCommands();
        QuickCommandStatusMessage = $"已删除快捷命令：{quickCommand.DisplayText}";
    }

    private void ClearQuickCommandEditor(bool clearStatus = true)
    {
        _editingQuickCommand = null;
        QuickCommandNameInput = string.Empty;
        QuickCommandTextInput = string.Empty;
        if (clearStatus)
        {
            QuickCommandStatusMessage = "可以新增或编辑控制台快捷命令。";
        }

        OnPropertyChanged(nameof(QuickCommandSaveButtonText));
    }

    private void RestoreDefaultQuickCommands()
    {
        ConsoleQuickCommands.Clear();
        foreach (var quickCommand in ConsoleQuickCommandDefaults.Create())
        {
            ConsoleQuickCommands.Add(quickCommand);
        }

        PersistQuickCommands();
        ClearQuickCommandEditor(clearStatus: false);
        QuickCommandStatusMessage = "已恢复默认快捷命令。";
    }

    private void PersistQuickCommands()
    {
        _settings.ConsoleQuickCommands = ConsoleQuickCommands.ToList();
        _appSettingsService.Save(_settings);
    }
}
