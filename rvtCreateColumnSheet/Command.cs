using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using rvtCreateColumnSheet.Models;
using rvtCreateColumnSheet.Views;
using System;

namespace rvtCreateColumnSheet
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]

    public class Command : IExternalCommand
    {
        internal static UIApplication uiapp;
        internal static UIDocument uidoc;
        internal static Document doc;

        const string commandName = "Создать лист пилона/колонны";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            uiapp = commandData.Application;
            uidoc = uiapp.ActiveUIDocument;
            doc = uidoc.Document;

            try
            {
                RevitModel revitModel = new RevitModel(uiapp, commandName);

                HostElement hostElement = revitModel.GetHostElement();

                if (hostElement != null && revitModel.CheckHostElement(hostElement))
                {
                    revitModel.CreateColumnSheet(hostElement);

                    return Result.Succeeded;
                }
                return Result.Cancelled;
            }
            catch (Exception ex)
            {
                new MessageWindow(commandName, ex.Message + "\n\n" + ex.StackTrace).ShowDialog();
                return Result.Cancelled;
            }
        }
    }
}
