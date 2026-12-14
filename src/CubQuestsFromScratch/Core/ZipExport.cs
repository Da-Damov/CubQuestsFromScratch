using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace CubQuestsFromScratch.Core;

/// <summary>Файл внутри ZIP: путь (папки с «/» на конце) и текстовые данные.</summary>
public sealed record ZipFileEntry(string Path, string Data);

/// <summary>
/// ZIP без сжатия (store) с UTF-8 именами: перенос zipStore/crc32 из HTML
/// (System.IO.Compression). Дерево папок проекта повторяется 1:1.
/// </summary>
public static class ZipExport
{
    public static byte[] Build(IEnumerable<ZipFileEntry> files, DateTimeOffset? timestamp = null)
    {
        var stamp = timestamp ?? DateTimeOffset.Now;
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in files)
            {
                var entry = archive.CreateEntry(file.Path, CompressionLevel.NoCompression);
                entry.LastWriteTime = stamp;
                using var stream = entry.Open();
                using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                writer.Write(file.Data ?? "");
            }
        }

        return buffer.ToArray();
    }

    /// <summary>Файлы проекта: папки — запись с «/» и пустыми данными, квесты — XML.</summary>
    public static List<ZipFileEntry> ProjectFiles(Project project, QuestXmlWriter writer)
    {
        var files = new List<ZipFileEntry>();
        Walk(project.Tree, "", files, writer);
        return files;
    }

    private static void Walk(
        IEnumerable<ProjectNode> nodes,
        string path,
        List<ZipFileEntry> files,
        QuestXmlWriter writer)
    {
        foreach (var node in nodes)
        {
            if (node.IsFolder)
            {
                var folderPath = path + node.Name + "/";
                files.Add(new ZipFileEntry(folderPath, ""));
                Walk(node.Children, folderPath, files, writer);
            }
            else if (node.IsQuest)
            {
                files.Add(new ZipFileEntry(path + node.File, writer.QuestXml(node)));
            }
        }
    }
}
