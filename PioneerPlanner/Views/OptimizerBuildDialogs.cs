using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using PioneerPlanner.Localization;
using PioneerPlanner.Models;
using PioneerPlanner.Services;

namespace PioneerPlanner.Views;

internal static class OptimizerBuildDialogs
{
    internal static void Attach(Window owner, ComparedBuild entry)
    {
        try
        {
            var shell = (owner as MainWindow) ?? (MainWindow)owner.Owner;
            var service = shell.Characters;
            var characters = service.LoadCharacters();
            var character = characters.SingleOrDefault(c => c.Id == entry.Constraints.Request.Profile.CharacterId);
            if (character == null || !CharacterBuildPlan.CanAttach(character, entry))
            { MessageBox.Show(owner, Loc.T("TargetBuild.Stale")); return; }
            if (!string.IsNullOrEmpty(character.TargetBuild) && MessageBox.Show(owner,
                Loc.F("TargetBuild.Replace", character.Name), Loc.T("TargetBuild.Attach"), MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            if (!CharacterBuildPlan.TryAttach(character, entry)) return;
            service.SaveCharacters(characters);
            shell.RefreshCharacters();
            MessageBox.Show(owner, Loc.F("TargetBuild.Attached", character.Name), Loc.T("TargetBuild.Attach"));
        }
        catch (Exception ex) { MessageBox.Show(owner, Loc.T("L100") + ex.Message); }
    }

    internal static void Save(Window owner, ComparedBuild entry, bool report, JsonElement classes, IReadOnlyDictionary<string, OptimizerUnit> units)
    {
        try
        {
            var p=entry.Constraints.Request.Profile;
            var dialog=new SaveFileDialog { Filter=Loc.T(report?"BuildFiles.TextFilter":"BuildFiles.Filter"), DefaultExt=report?".txt":".ppbuild", AddExtension=true,
                FileName=$"{p.ClassName}-{p.SectionId}-Lv{entry.Constraints.Request.TargetLevel}", OverwritePrompt=true };
            if(dialog.ShowDialog(owner)!=true) return;
            SafeUserExport.Write(dialog.FileName,report?OptimizerBuildFiles.Report(entry,classes,units):OptimizerBuildFiles.Serialize(entry),new System.Text.UTF8Encoding(false));
            MessageBox.Show(owner,Loc.T("BuildFiles.Saved"),Loc.T("Optimizer.Title"));
        }
        catch(Exception ex) { MessageBox.Show(owner,Loc.T("L100")+ex.Message); }
    }
    internal static ComparedBuild? Open(Window owner, JsonElement classes, IReadOnlyDictionary<string, OptimizerUnit> units)
    {
        var dialog=new OpenFileDialog { Filter=Loc.T("BuildFiles.Filter"), CheckFileExists=true, Multiselect=false };
        if(dialog.ShowDialog(owner)!=true) return null;
        try { return OptimizerBuildFiles.Read(dialog.FileName,classes,units); }
        catch(Exception ex) { MessageBox.Show(owner,Loc.T("BuildFiles.Invalid")+"\n"+ex.Message); return null; }
    }
}
