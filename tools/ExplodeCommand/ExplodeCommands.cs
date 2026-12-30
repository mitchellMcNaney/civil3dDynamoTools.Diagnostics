using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Civil.DatabaseServices;
using CivilDynamoTools.Diagnostics.Probe;

[assembly: CommandClass(typeof(CivilDynamoTools.ExplodeCommand.ExplodeCommands))]

namespace CivilDynamoTools.ExplodeCommand;

/// <summary>
/// Runs the same explode test as the Dynamo node, started from AutoCAD instead. For a disposable scratch
/// drawing only. Pressing Esc at the prompt is the control run: it shows DBMOD without reading anything.
/// </summary>
public static class ExplodeCommands
{
    /// <summary>Document context: AutoCAD locks the drawing for the command.</summary>
    [CommandMethod("CDTEXPLODE")]
    public static void InDocumentContext() => Run(ProbeHost.Command);

    /// <summary>Application context: no automatic lock, so it also runs the variants that take one.</summary>
    [CommandMethod("CDTEXPLODESESSION", CommandFlags.Session)]
    public static void InApplicationContext() => Run(ProbeHost.SessionCommand);

    private static void Run(ProbeHost host)
    {
        Document? document = Application.DocumentManager.MdiActiveDocument;
        if (document is null)
            return;
        Editor editor = document.Editor;

        var options = new PromptEntityOptions("\nSCRATCH DRAWING ONLY. Select one segment label (Esc = control run): ");
        options.SetRejectMessage("\nThat is not a Civil 3D label.");
        // Only the general label class is checked here; the test itself reports a label it cannot use.
        options.AddAllowedClass(typeof(Label), exactMatch: false);
        PromptEntityResult picked = editor.GetEntity(options);
        if (picked.Status != PromptStatus.OK)
        {
            editor.WriteMessage($"\nControl run: nothing was read. DBMOD = {Application.GetSystemVariable("DBMOD")}\n");
            return;
        }

        try
        {
            ExplodeExperimentResult result = ExplodeExperiment.Run(document, picked.ObjectId, host, includeTextShapes: false);

            // With LOGFILEMODE on, AutoCAD saves the command line to disk, so drawing content is left out.
            bool logged = Convert.ToInt32(Application.GetSystemVariable("LOGFILEMODE")) != 0;
            editor.WriteMessage(logged
                ? "\nLOGFILEMODE is on, so label text is not shown.\n"
                : "\n" + LocalText(result));
            editor.WriteMessage("\n----- SHAREABLE: copy from here -----\n" + result.Shareable(ExplodeExperiment.Revision)
                + "\n----- to here -----\n");
        }
        catch (System.Exception ex)
        {
            editor.WriteMessage($"\nThe test stopped: {ex.GetType().Name}: {ex.Message}\n");
        }
    }

    /// <summary>For comparing with the screen. Contains drawing content.</summary>
    private static string LocalText(ExplodeExperimentResult result)
    {
        var text = new StringBuilder("LOCAL RESULTS - contain drawing content, do not share\n");
        text.AppendLine($"Active command: {result.ActiveCommand}");
        foreach (ExplodeVariantResult v in result.Variants)
        {
            text.AppendLine($"{v.Report.Variant}:");
            foreach (ExplodedText t in v.Trace?.Texts ?? [])
            {
                string oneLine = t.Text.ReplaceLineEndings(" | ");
                text.AppendLine($"  text [{oneLine}] {t.Kind}, {t.Source}, level {t.Level}, at {t.Position.X:F4}, {t.Position.Y:F4}, "
                    + $"rotation {t.RotationDegrees:F4}, height {t.Height}, {t.Attachment}, layer {t.Layer}");
            }
            foreach (ExplodedBlock b in v.Trace?.Blocks ?? [])
                text.AppendLine($"  block {b.Name}, definition {b.Handle}, created during run: {(b.CreatedDuringRun ? "yes" : "no")}");
            foreach (ProbeFailure f in v.Failures)
                text.AppendLine($"  {f.Step}: {f.Kind}: {f.LocalMessage}");
        }
        return text.ToString();
    }
}
