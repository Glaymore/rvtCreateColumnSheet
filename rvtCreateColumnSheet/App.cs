using Autodesk.Revit.UI;
using System;
using System.Linq;
using System.Reflection;
using System.Windows.Media.Imaging;

namespace rvtCreateColumnSheet
{
    internal class rvtCreateColumnSheetApp : IExternalApplication
    {
        private const string TabName = "DOGMA_TabName";
        private const string PanelName = "PanelName";

        public Result OnStartup(UIControlledApplication application)
        {
            try
            {
                string assemblyName = Assembly.GetExecutingAssembly().Location;
                try
                {
                    application.CreateRibbonTab(TabName);
                }
                catch { }

                RibbonPanel ribbonPanel = application.GetRibbonPanels(TabName).FirstOrDefault(p => p.Name == PanelName);

                if (ribbonPanel == null)
                {
                    ribbonPanel = application.CreateRibbonPanel(TabName, PanelName);
                }

                PushButtonData buttonData = new PushButtonData(name: "rvtCreateColumnSheet", text: $"rvtCreateColumnSheet{Environment.NewLine}", assemblyName: assemblyName, className: "rvtCreateColumnSheet.Command");

                PushButton pushButton = ribbonPanel.AddItem(buttonData) as PushButton;

                pushButton.Image = new BitmapImage(new Uri(@"pack://application:,,,/rvtCreateColumnSheet;component/Icons/Icon_16.ico"));
                pushButton.LargeImage = new BitmapImage(new Uri(@"pack://application:,,,/rvtCreateColumnSheet;component/Icons/Icon_32.ico"));
                pushButton.ToolTip = "";

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("Error: rvtCreateColumnSheet", ex.StackTrace);
                return Result.Failed;
            }
        }
        public Result OnShutdown(UIControlledApplication application)
        {
            try
            {
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("Error: rvtCreateColumnSheet", ex.StackTrace);
                return Result.Failed;
            }
        }
    }
}
