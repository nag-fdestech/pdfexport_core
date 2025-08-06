using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.ApplicationServices.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using System.IO;
using System.IO.Compression;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.EditorInput;
using System.Collections.Generic;
using Autodesk.AutoCAD.PlottingServices;
using System;
using System.Linq;
using System.Text.RegularExpressions;
using Document = Autodesk.AutoCAD.ApplicationServices.Document;
using Autodesk.AutoCAD.DatabaseServices.Filters;
using System.Reflection;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;
using System.Reflection.Metadata;
using PdfSharpCore.Pdf;
using PdfSharpCore.Pdf.IO;
using System.Diagnostics;




[assembly: CommandClass(typeof(GCADPDF.Class1))]
[assembly: ExtensionApplication(null)]

namespace GCADPDF
{
    public class Class1 : IExtensionApplication
    {

        public void Initialize()
        {

        }
        public void Terminate()
        {

        }
        [CommandMethod("PDFExport")]
        public void Start()
        {
            try
            {
                LogTrace("Command started");
                string rootFolder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                LogTrace(rootFolder);
                string tempFolderPath = Path.Combine(rootFolder, "Temp");
                if (!Directory.Exists(tempFolderPath))
                {
                    Directory.CreateDirectory(tempFolderPath);
                }
                foreach (string file in Directory.GetFiles(tempFolderPath))
                {
                    File.Delete(file);
                }
                //This method Generates the PDF of the each TitleBlock in the Model space and saves them in the rootFolder location
                PlotModelSpace(tempFolderPath);
                Document doc = Application.DocumentManager.MdiActiveDocument;
                Database db = doc.Database;
                Editor ed = doc.Editor;

                //Prompt for the location to save the Merged PDF
                PromptSaveFileOptions savePDFfile = new PromptSaveFileOptions("Enter PDF Name:");
                savePDFfile.DialogCaption = "Select PDF Save location";
                savePDFfile.InitialDirectory = rootFolder;
                savePDFfile.Filter = "PDF File|*.pdf";
                PromptFileNameResult selRes = ed.GetFileNameForSave(savePDFfile);
                if (selRes.Status != PromptStatus.OK) return;
                ed.WriteMessage("\nUser Selected: {0}", selRes.StringResult);
                ed.WriteMessage("\nUser Selected: {0}", tempFolderPath + "closed fdfasfsaafsfsfsfsd");
                //This method will Merge the individual PDF's at rootFolder and save the Merged pdf in the Prompt location
                //MergePDF(tempFolderPath, selRes.StringResult);
                RunExe(rootFolder+ "\\MergeFile.exe");
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                LogTrace("AutoCAD Exception: " + ex.ToString());
                LogTrace("Stack Trace: " + ex.StackTrace);
                LogTrace("Inner Exception: " + ex.InnerException);
            }
            catch (System.Exception ex)
            {
                LogTrace("Main Exception: " + ex.ToString());
                LogTrace("Stack Trace: " + ex.StackTrace);
                LogTrace("Inner Exception: " + ex.InnerException);
            }
        }
        private void LogTrace(string format)
        {
            Application.DocumentManager.MdiActiveDocument.Editor.WriteMessage(format + "\n");//, args);
        }
        public void PlotModelSpace(string rootFolder)
        {
            // Get the current document and database, and start a transaction
            Document acDoc = Application.DocumentManager.MdiActiveDocument;
            Database acCurDb = acDoc.Database;
            List<Extents2d> plotExt = TitleBlockExtents();
            for (int i = 0; i < plotExt.Count; i++)
            {
                using (Transaction acTrans = acCurDb.TransactionManager.StartTransaction())
                {
                    BlockTableRecord btr = (BlockTableRecord)acTrans.GetObject(acDoc.Database.CurrentSpaceId, OpenMode.ForRead);

                    Layout acLayout = (Layout)acTrans.GetObject(btr.LayoutId, OpenMode.ForRead);

                    // Get the PlotInfo from the layout
                    using (PlotInfo acPlInfo = new PlotInfo())
                    {
                        acPlInfo.Layout = acLayout.ObjectId;

                        // Get a copy of the PlotSettings from the layout
                        using (PlotSettings acPlSet = new PlotSettings(acLayout.ModelType))
                        {
                            acPlSet.CopyFrom(acLayout);

                            // Update the PlotSettings object
                            PlotSettingsValidator acPlSetVdr = PlotSettingsValidator.Current;

                            // Set the plot scale
                            acPlSetVdr.SetUseStandardScale(acPlSet, true);
                            acPlSetVdr.SetStdScaleType(acPlSet, StdScaleType.ScaleToFit);

                            // Center the plot
                            acPlSetVdr.SetPlotCentered(acPlSet, true);

                            // Set the plot device to use
                            acPlSetVdr.SetPlotConfigurationName(acPlSet, "DWG To PDF.pc3", "ARCH_D_(36.00_X_24.00_Inches)");

                            foreach (string plotStyle in PlotSettingsValidator.Current.GetPlotStyleSheetList())
                            {
                                if (plotStyle == "Gaylord-line-weights.ctb")
                                {
                                    acPlSetVdr.SetCurrentStyleSheet(acPlSet, "Gaylord-line-weights.ctb");
                                    break;
                                }
                            }

                            acPlSetVdr.SetPlotRotation(acPlSet, PlotRotation.Degrees000);

                            // Set the plot type        
                            acPlSetVdr.SetPlotType(acPlSet, Autodesk.AutoCAD.DatabaseServices.PlotType.Window);
                            // Defines the area to output
                            acPlSetVdr.SetPlotWindowArea(acPlSet, new Extents2d(plotExt[i].MinPoint.X, plotExt[i].MinPoint.Y, plotExt[i].MaxPoint.X, plotExt[i].MaxPoint.Y));

                            // Set the plot info as an override since it will
                            // not be saved back to the layout
                            acPlInfo.OverrideSettings = acPlSet;

                            // Validate the plot info  
                            using (PlotInfoValidator acPlInfoVdr = new PlotInfoValidator())
                            {
                                acPlInfoVdr.MediaMatchingPolicy = MatchingPolicy.MatchEnabled;
                                acPlInfoVdr.Validate(acPlInfo);

                                Application.SetSystemVariable("BACKGROUNDPLOT", 0);
                                // Check to see if a plot is already in progress
                                if (PlotFactory.ProcessPlotState == ProcessPlotState.NotPlotting)
                                {
                                    using (PlotEngine acPlEng = PlotFactory.CreatePublishEngine())
                                    {
                                        // Track the plot progress with a Progress dialog
                                        using (PlotProgressDialog acPlProgDlg = new PlotProgressDialog(false, 1, true))
                                        {
                                            using ((acPlProgDlg))
                                            {
                                                // Define the status messages to display 
                                                // when plotting starts
                                                acPlProgDlg.set_PlotMsgString(PlotMessageIndex.DialogTitle, "Plot Progress");
                                                acPlProgDlg.set_PlotMsgString(PlotMessageIndex.CancelJobButtonMessage, "Cancel Job");
                                                acPlProgDlg.set_PlotMsgString(PlotMessageIndex.CancelSheetButtonMessage, "Cancel Sheet");
                                                acPlProgDlg.set_PlotMsgString(PlotMessageIndex.SheetSetProgressCaption, "Sheet Set Progress");
                                                acPlProgDlg.set_PlotMsgString(PlotMessageIndex.SheetProgressCaption, "Sheet Progress");

                                                // Set the plot progress range
                                                acPlProgDlg.LowerPlotProgressRange = 0;
                                                acPlProgDlg.UpperPlotProgressRange = 100;
                                                acPlProgDlg.PlotProgressPos = 0;

                                                // Display the Progress dialog
                                                acPlProgDlg.OnBeginPlot();
                                                acPlProgDlg.IsVisible = true;

                                                // Start to plot the layout
                                                acPlEng.BeginPlot(acPlProgDlg, null);

                                                // Define the plot output
                                                acPlEng.BeginDocument(acPlInfo, acDoc.Name, null, 1, true, rootFolder + "\\" + "Plot" + i + ".pdf");

                                                // Display information about the current plot
                                                acPlProgDlg.set_PlotMsgString(PlotMessageIndex.Status, "Plotting: " + acDoc.Name + " - " + acLayout.LayoutName);

                                                // Set the sheet progress range
                                                acPlProgDlg.OnBeginSheet();
                                                acPlProgDlg.LowerSheetProgressRange = 0;
                                                acPlProgDlg.UpperSheetProgressRange = 100;
                                                acPlProgDlg.SheetProgressPos = 0;

                                                // Plot the first sheet/layout
                                                using (PlotPageInfo acPlPageInfo = new PlotPageInfo())
                                                {
                                                    acPlEng.BeginPage(acPlPageInfo, acPlInfo, true, null);
                                                }

                                                acPlEng.BeginGenerateGraphics(null);
                                                acPlEng.EndGenerateGraphics(null);

                                                // Finish plotting the sheet/layout
                                                acPlEng.EndPage(null);
                                                acPlProgDlg.SheetProgressPos = 100;
                                                acPlProgDlg.OnEndSheet();

                                                // Finish plotting the document
                                                acPlEng.EndDocument(null);

                                                // Finish the plot
                                                acPlProgDlg.PlotProgressPos = 100;
                                                acPlProgDlg.OnEndPlot();
                                                acPlEng.EndPlot(null);
                                            }
                                        }
                                        acPlEng.Destroy();
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
        public List<Extents2d> TitleBlockExtents()
        {
            List<Extents2d> titleExt = new List<Extents2d>();
            Document acDoc = Application.DocumentManager.MdiActiveDocument;
            Database acCurDb = acDoc.Database;
            List<ObjectId> entID = ExtractAttributes(acDoc, acCurDb);
            using (Transaction tx = acCurDb.TransactionManager.StartTransaction())
            {
                foreach (ObjectId entId in entID)
                {
                    Entity ent = tx.GetObject(entId, OpenMode.ForRead) as Entity;
                    if (ent != null)
                    {
                        BlockReference br = ent as BlockReference;
                        if (br != null)
                        {
                            titleExt.Add(new Extents2d(br.GeometricExtents.MinPoint.X, br.GeometricExtents.MinPoint.Y, br.GeometricExtents.MaxPoint.X, br.GeometricExtents.MaxPoint.Y));
                        }
                    }
                }
                //  titleExt.Reverse();
            }
            return titleExt;
        }
        public void MergePDF(string pdfspath, string OutputFile)
        {
            try
            {
                LogTrace(" Started fsfsdffsdf");
                //Check if the Merged PDF already exists, if exists delete it
                if (File.Exists(OutputFile))
                    File.Delete(OutputFile);
                string[] files = Directory.GetFiles(pdfspath, "*.pdf");
                IEnumerable<string> query = files.OrderBy(file => file.Length).ThenBy(file => file);
                string[] pdffiles = query.ToArray();
                foreach (string pdf in pdffiles)
                {
                    LogTrace(pdf);
                }
                PdfDocument outputPDF = new PdfDocument();
                for (int i = 0; i < pdffiles.Count(); i++)
                {
                    PdfDocument singlePDF = PdfReader.Open(pdffiles[i], PdfDocumentOpenMode.Import);
                    for (int j = 0; j < singlePDF.PageCount; j++)
                    {
                        outputPDF.AddPage(singlePDF.Pages[j]);
                    }
                    File.Delete(singlePDF.FullPath);
                }
                outputPDF.Save(OutputFile);

            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                LogTrace("AutoCAD Exception: " + ex.ToString());
                LogTrace("Stack Trace: " + ex.StackTrace);
                LogTrace("Inner Exception: " + ex.InnerException);
            }
        }
        public List<ObjectId> ExtractAttributes(Document doc, Database db)
        {
            List<ObjectId> sortedBlockIds = new List<ObjectId>();
            Editor editor = doc.Editor;
            // Prompt the user to select the blocks containing attributes
            TypedValue[] flt = { new TypedValue(0, "INSERT"), new TypedValue(2, "D-SIZE_TITLEBLOCK") };
            PromptSelectionResult rs = doc.Editor.SelectAll(new SelectionFilter(flt));
            using (Transaction trans = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = trans.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;
                BlockTableRecord modelSpace = trans.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead) as BlockTableRecord;
                Dictionary<ObjectId, string> blockSheetNumbers = new Dictionary<ObjectId, string>();
                // Iterate through the selected blocks
                foreach (SelectedObject selectedObject in rs.Value)
                {
                    if (selectedObject.ObjectId.ObjectClass.DxfName == "INSERT")
                    {
                        BlockReference blockRef = trans.GetObject(selectedObject.ObjectId, OpenMode.ForRead) as BlockReference;
                        if (blockRef != null)
                        {
                            // Get the attributes of the block reference
                            foreach (ObjectId attributeId in blockRef.AttributeCollection)
                            {
                                DBObject attributeObj = trans.GetObject(attributeId, OpenMode.ForRead);
                                AttributeReference attribute = attributeObj as AttributeReference;
                                if (attribute != null)
                                {
                                    if (attribute.Tag == "SHEET_NUMBER")
                                    {
                                        string attributeValue = attribute.TextString;
                                        blockSheetNumbers.Add(selectedObject.ObjectId, attributeValue);
                                    }
                                }
                            }
                        }
                    }
                }
                var sortedSheetNumbers = blockSheetNumbers.GroupBy(pair => pair.Value).OrderBy(group => group.Key).Select(group => group.Last()).ToDictionary(pair => pair.Key, pair => pair.Value);
                // Retrieve ObjectIds of blocks based on sorted sheet numbers
                foreach (var pair in sortedSheetNumbers)
                {
                    sortedBlockIds.Add(pair.Key);
                }
            }
            return sortedBlockIds;
        }

        public void RunExe(string exePath)
        {
            try
            {
                // Ensure the exePath is valid
                if (string.IsNullOrEmpty(exePath))
                {
                    Console.WriteLine("The executable path is invalid.");
                    return;
                }

                // Create a new process start info object
                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = exePath,     // The path to the executable
                    RedirectStandardOutput = true,   // To capture the output of the exe
                    RedirectStandardError = true,    // To capture any errors
                    UseShellExecute = false,        // Set to false to redirect output and error
                    CreateNoWindow = true           // Don't create a window when running the process
                };

                // Start the process
                using (Process process = Process.Start(startInfo))
                {
                    if (process != null)
                    {
                        // Optionally read the output from the external process
                        string output = process.StandardOutput.ReadToEnd();
                        string error = process.StandardError.ReadToEnd();

                        // Wait for the process to exit
                        process.WaitForExit();

                        // Output the results (can be removed if not needed)
                        Console.WriteLine("Output: " + output);
                        if (!string.IsNullOrEmpty(error))
                        {
                            Console.WriteLine("Error: " + error);
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                // Handle any errors that occurred while starting the process
                Console.WriteLine("Error occurred while trying to run the exe: " + ex.Message);
            }
        }

    }
}
