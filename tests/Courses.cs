using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RidingPrompts.Tests;

/// <summary>Every course of the game as the planner sees it, written by the game for a horse with trust 60.</summary>
internal static class Courses
{
    public static IReadOnlyList<(string Name, string Mode, Course Course)> All { get; } = Read().ToList();

    private static IEnumerable<(string, string, Course)> Read()
    {
        var blocks = File.ReadAllText(Path.Combine(Path.GetDirectoryName(typeof(Courses).Assembly.Location)!, "courses.txt")).Split("== ").Skip(1);
        foreach (var block in blocks)
        {
            var lines = block.Split('\n');
            var head = lines[0].Split(' ');
            yield return (head[2].Replace("course.", ""), head[3], Course.Read(lines.Skip(1)));
        }
    }
}
