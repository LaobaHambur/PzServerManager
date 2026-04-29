using System.IO;
using System.Text;
using PzServerManager.Core.Models;
using PzServerManager.Core.Services.Abstractions;

namespace PzServerManager.Infrastructure.Services.Runtime;

public sealed class ServerIniService : IServerIniService
{
    public ServerIniDocument Load(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new InvalidOperationException("未指定服务器配置文件路径。");
        }

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("未找到服务器配置文件。", filePath);
        }

        var lines = File.ReadAllLines(filePath, Encoding.UTF8).ToList();
        var options = new List<ServerIniOptionEntry>();
        var pendingComments = new List<string>();

        for (var i = 0; i < lines.Count; i++)
        {
            var rawLine = lines[i];
            var line = rawLine.Trim();

            if (string.IsNullOrWhiteSpace(line))
            {
                pendingComments.Clear();
                continue;
            }

            if (line.StartsWith('#'))
            {
                pendingComments.Add(line.TrimStart('#').Trim());
                continue;
            }

            var separatorIndex = rawLine.IndexOf('=');
            if (separatorIndex <= 0)
            {
                pendingComments.Clear();
                continue;
            }

            var key = rawLine[..separatorIndex].Trim();
            var value = rawLine[(separatorIndex + 1)..];

            options.Add(new ServerIniOptionEntry
            {
                Key = key,
                Value = value,
                OriginalValue = value,
                LineIndex = i,
                CommentLines = [..pendingComments]
            });

            pendingComments.Clear();
        }

        return new ServerIniDocument
        {
            FilePath = filePath,
            Lines = lines,
            Options = options
        };
    }

    public void Save(ServerIniDocument document)
    {
        if (document.Lines.Count == 0)
        {
            throw new InvalidOperationException("配置文件内容为空，无法保存。");
        }

        var outputLines = document.Lines.ToArray();
        foreach (var option in document.Options)
        {
            if (option.LineIndex < 0 || option.LineIndex >= outputLines.Length)
            {
                continue;
            }

            outputLines[option.LineIndex] = $"{option.Key}={option.Value}";
        }

        File.WriteAllLines(document.FilePath, outputLines, new UTF8Encoding(false));
    }
}
