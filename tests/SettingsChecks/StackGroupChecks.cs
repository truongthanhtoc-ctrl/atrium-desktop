using Atrium.Settings;

internal static class StackGroupChecks
{
    public static void Run()
    {
        var original = new BarSettings
        {
            FolderStackGroups = [new FolderStackGroup { Name = "Office", Folders = [@"C:\Docs"], Files = [@"C:\Plan.pdf"] }],
        };
        var clone = original.Clone();
        clone.FolderStackGroups[0].Name = "Renamed";
        clone.FolderStackGroups[0].Folders.Clear();
        clone.FolderStackGroups[0].Files.Add(@"C:\Other.pdf");
        clone.FolderStackGroups.Add(new FolderStackGroup { Name = "Projects" });
        if (original.FolderStackGroups.Count != 1 || original.FolderStackGroups[0].Name != "Office" ||
            original.FolderStackGroups[0].Folders.Count != 1 || original.FolderStackGroups[0].Files.Count != 1)
        {
            throw new InvalidOperationException("Stack groups and their item lists must be deeply cloned.");
        }

        var session = new SettingsSession();
        session.ApplyInitialState(original, original, "test", 1);
        session.Draft.FolderStackGroups[0].Name = "Projects";
        if (!session.HasUnsavedChanges || session.Saved.FolderStackGroups[0].Name != "Office")
            throw new InvalidOperationException("Renaming a stack must enable Save without modifying the saved baseline.");
        session.Revert();
        session.Draft.FolderStackGroups[0].Folders.Clear();
        session.Draft.FolderStacks.Add(@"C:\Docs");
        if (!session.HasUnsavedChanges || session.Saved.FolderStackGroups[0].Folders.Count != 1)
            throw new InvalidOperationException("Moving a stack item must preserve the saved group until Save is clicked.");
        session.Revert();
        if (session.Draft.FolderStackGroups[0].Folders.Count != 1 || session.Draft.FolderStacks.Count != 0 || session.HasUnsavedChanges)
            throw new InvalidOperationException("Revert must restore the original group and its items.");
        Console.WriteLine("Stack group cloning, dirty tracking and revert checks passed.");
    }
}
