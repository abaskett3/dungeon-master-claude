namespace Dmc.SlipTest;

/// <summary>
/// A fork-mode arm given as a kit folder (spec 044): a folder laid out as the repository's <c>kit/</c>, whose files the
/// copy gets in place of the DMC folder's generated files before each of that arm's runs, so a trial can change a
/// skill, a template or the settings as well as the rules. The table is <c>Dmc.Kit.GeneratedFiles.Table</c>'s, which
/// says where <c>dmc install</c> puts each part.
/// </summary>
internal static class ArmKit
{
    /// <summary>The parts of a kit and where each goes in a DMC folder; a name that ends in <c>/</c> is a folder.</summary>
    public static readonly (string Source, string Target)[] Table =
    [
        ("dm-rules.md", "CLAUDE.md"),
        ("settings.json", ".claude/settings.json"),
        ("skills/", ".claude/skills/"),
        ("templates/", "templates/"),
        ("migrations/", "migrations/"),
    ];

    /// <summary>The text with which Claude Code (2.1.33x) starts a skill it loads: this, the skill's folder, a blank line, then the skill's body.</summary>
    public const string SkillHeader = "Base directory for this skill: ";

    /// <summary>
    /// The marks with which a skill's body places its arguments or a variable, which Claude Code fills in when it loads
    /// the skill: a load of such a skill is not its body as the file holds it, so a kit may not have one (no DMC skill does).
    /// </summary>
    static readonly string[] Placeholders = ["$ARGUMENTS", "$0", "$1", "$2", "$3", "$4", "$5", "$6", "$7", "$8", "$9", "${"];

    /// <summary>The line Claude Code adds after a skill's body for arguments the body does not place.</summary>
    const string ArgumentsMark = "\n\nARGUMENTS: ";

    /// <summary>The rules file of an arm: the file itself, or a kit's <c>dm-rules.md</c>.</summary>
    /// <param name="arm">The arm.</param>
    public static string RulesFile(Arm arm) => arm.IsKit ? Path.Combine(arm.Source, "dm-rules.md") : arm.Source;

    /// <summary>
    /// Refuses a kit folder that has no <c>dm-rules.md</c>, that holds anything the table does not name or a part of the
    /// wrong kind (a file where the table names a folder, or the other way), or a skill that places its arguments.
    /// </summary>
    /// <param name="name">The arm's name.</param>
    /// <param name="kit">The kit folder.</param>
    /// <exception cref="SlipTestException">The folder is not a kit.</exception>
    public static void Check(string name, string kit)
    {
        if (!File.Exists(Path.Combine(kit, "dm-rules.md")))
            throw new SlipTestException($"trial.json: arm {name}: the kit folder {kit} has no dm-rules.md");
        var known = Table.Select(t => t.Source.TrimEnd('/')).ToHashSet(StringComparer.Ordinal);
        foreach (string entry in Directory.EnumerateFileSystemEntries(kit))
            if (!known.Contains(Path.GetFileName(entry)))
                throw new SlipTestException($"trial.json: arm {name}: the kit folder holds {Path.GetFileName(entry)}, which is not part of a kit (dm-rules.md, settings.json, skills/, templates/, migrations/)");
        foreach (var (source, _) in Table)
        {
            string path = Path.Combine(kit, source.TrimEnd('/'));
            bool folder = source.EndsWith('/');
            if (folder ? File.Exists(path) : Directory.Exists(path))
                throw new SlipTestException($"trial.json: arm {name}: the kit's {source.TrimEnd('/')} is a {(folder ? "file" : "folder")}, and must be a {(folder ? "folder" : "file")}");
        }
        foreach (var (skill, body) in Skills(new Arm(name, kit, IsKit: true)))
            if (Placeholders.Any(m => body.Contains(m, StringComparison.Ordinal)))
                throw new SlipTestException($"trial.json: arm {name}: the kit's skill {skill} places its arguments or a variable in its body ($ARGUMENTS, $1, ${{...}}), which Claude Code fills in when it loads it, so the runner cannot give the history that skill");
    }

    /// <summary>
    /// Puts the copy's generated files back as the DMC folder has them: each file of the table copied or, when the DMC
    /// folder has none, deleted; each folder replaced whole.
    /// </summary>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="copy">The copy folder.</param>
    public static void Reset(string folder, string copy)
    {
        foreach (var (_, target) in Table)
        {
            string from = Path.Combine(folder, target), to = Path.Combine(copy, target);
            if (target.EndsWith('/'))
                Folders.Replace(from, to);
            else if (File.Exists(from))
                File.Copy(from, to, overwrite: true);
            else if (File.Exists(to))
                File.Delete(to);
        }
    }

    /// <summary>
    /// Lays a kit over the copy, after <see cref="Reset"/>: each file of the kit in its place; each of its skills in
    /// place of the copy's skill of that name, whole; its templates and migrations over the copy's, file by file. A part
    /// the kit leaves out stays as the DMC folder has it.
    /// </summary>
    /// <param name="kit">The kit folder.</param>
    /// <param name="copy">The copy folder.</param>
    public static void Lay(string kit, string copy)
    {
        foreach (var (source, target) in Table)
        {
            string from = Path.Combine(kit, source), to = Path.Combine(copy, target);
            if (!source.EndsWith('/'))
            {
                if (File.Exists(from))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                    File.Copy(from, to, overwrite: true);
                }
                continue;
            }
            if (!Directory.Exists(from))
                continue;
            if (source == "skills/")
                foreach (string skill in Directory.EnumerateDirectories(from))
                    Folders.Replace(skill, Path.Combine(to, Path.GetFileName(skill)));
            else
                Folders.CopyTree(from, to);
        }
    }

    /// <summary>The body of each skill of a kit, by its folder's name (<see cref="Body"/>); none for a rules-file arm.</summary>
    /// <param name="arm">The arm.</param>
    public static Dictionary<string, string> Skills(Arm arm)
    {
        var skills = new Dictionary<string, string>(StringComparer.Ordinal);
        string dir = Path.Combine(arm.Source, "skills");
        if (!arm.IsKit || !Directory.Exists(dir))
            return skills;
        foreach (string skill in Directory.EnumerateDirectories(dir))
        {
            string file = Path.Combine(skill, "SKILL.md");
            if (File.Exists(file))
                skills[Path.GetFileName(skill)] = Body(File.ReadAllText(file));
        }
        return skills;
    }

    /// <summary>
    /// A skill's body as Claude Code sends it: the text after its front matter (the lines from a first <c>---</c> to the
    /// next), with line ends as <c>\n</c> and white space at either end trimmed.
    /// </summary>
    /// <param name="skillMd">The text of a <c>SKILL.md</c>.</param>
    public static string Body(string skillMd)
    {
        string text = skillMd.Replace("\r\n", "\n", StringComparison.Ordinal);
        if (text.StartsWith("---\n", StringComparison.Ordinal))
        {
            int end = text.IndexOf("\n---", 3, StringComparison.Ordinal);
            if (end >= 0)
            {
                int after = text.IndexOf('\n', end + 4);
                text = after < 0 ? "" : text[(after + 1)..];
            }
        }
        return text.Trim();
    }

    /// <summary>
    /// The skill a recorded text loads, when it is one Claude Code wrote on loading a skill of the copy: its name (the
    /// folder's), the part to keep before the body (the header line and the blank line), and the part to keep after it
    /// (an <c>ARGUMENTS:</c> line), and the recorded body between them; null otherwise. A load with no blank line after
    /// its header has an empty body, and is left as it is.
    /// </summary>
    /// <param name="text">A text of the log.</param>
    /// <param name="copy">The copy folder.</param>
    public static (string Name, string Head, string Tail, string Body)? Load(string text, string copy)
    {
        if (!text.StartsWith(SkillHeader, StringComparison.Ordinal))
            return null;
        int blank = text.IndexOf("\n\n", StringComparison.Ordinal);
        string dir = (blank < 0 ? text : text[..blank])[SkillHeader.Length..].Trim();
        string skills = Path.Combine(copy, ".claude", "skills");
        if (!Folders.IsInside(dir, skills) || Folders.Full(dir).Equals(Folders.Full(skills), Folders.PathComparison))
            return null;
        string name = Path.GetFileName(Folders.Full(dir));
        if (blank < 0)
            return (name, text, "", "");
        string rest = text[(blank + 2)..];
        int args = rest.LastIndexOf(ArgumentsMark, StringComparison.Ordinal);
        return args < 0
            ? (name, text[..(blank + 2)], "", rest)
            : (name, text[..(blank + 2)], rest[args..], rest[..args]);
    }
}
