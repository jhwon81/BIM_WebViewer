using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using Autodesk.Internal.Windows;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Common_glTF_Exporter;
using Common_glTF_Exporter.Core;
using Common_glTF_Exporter.Utils;
using Common_glTF_Exporter.ViewModel;
using Common_glTF_Exporter.Windows.MainWindow;
using Theme = Common_glTF_Exporter.Utils.Theme;
using View = Autodesk.Revit.DB.View;
using Common_glTF_Exporter.Materials;
using RED;

namespace Revit_glTF_Exporter
{
    /// <summary>
    /// Interaction logic for Settings.xaml.
    /// </summary>
    /// 
    public partial class MainWindow : Window
    {
        public MainWindow(View view)
        {
            //DataUtil.UnitsViewModel = new UnitsViewModel();
            //this.DataContext = DataUtil.UnitsViewModel;
            //MainView = this;
            //DataUtil.doc = ExternalApplication.RevitCollectorService.GetDocument();

            //this.InitializeComponent();

            //ComboUnits.Set(DataUtil.doc);
            //DataUtil.View = view;

            //UpdateForm.Run(this.MainWindow_Border);
            //LabelVersion.Update(DataUtil.UnitsViewModel);

            //Theme.ApplyDarkLightMode(this.Resources.MergedDictionaries[0]);
            //DataUtil.TexturePaths = TextureLocation.GetPaths();
            //ExportLog.StartLog();
        }

        public static MainWindow MainView { get; set; }


        // SettingsConfig 설정값 옮길차례 ------------ 
        private void OnExportView(object sender, RoutedEventArgs e) // 필요한것들은 View3D, 
        {
            //string format = string.Concat(".", SettingsConfig.GetValue("format"));
            //LogConfiguration.SaveConfig();
            View3D exportView = DataUtil.View as View3D;

            //string fileName = SettingsConfig.GetValue("fileName");
            //bool dialogResult = FilesHelper.AskToSave(ref fileName, string.Empty, format);
            //if (dialogResult != true)
            //{
            //    return;
            //}

            //string directory = fileName.Replace(format, string.Empty);
            //string nameOnly = System.IO.Path.GetFileNameWithoutExtension(fileName);

            //SettingsConfig.SetValue("path", directory);
            //SettingsConfig.SetValue("fileName", nameOnly);

            //int numberRuns = int.Parse(SettingsConfig.GetValue("runs"));
            //int incrementRun = numberRuns + 1;
            //SettingsConfig.SetValue("runs", incrementRun.ToString());

            //int elemInView = elementsInView.Count;
            //ExportLog.Write($"{elemInView} elements will be exported");
            //ProgressBarWindow progressBar = ProgressBarWindow.Create(elemInView + 1, 0, "Converting elements...", this);

            // Use our custom implementation of IExportContext as the exporter context.
            GLTFExportContext ctx = new GLTFExportContext(DataUtil.doc);

            // Create a new custom exporter with the context.
            CustomExporter exporter = new CustomExporter(DataUtil.doc, ctx);
            exporter.ShouldStopOnError = false;

#if REVIT2019
            exporter.Export(exportView);
#else
            exporter.Export(exportView as View);
#endif

            //Analytics.Send("exported", SettingsConfig.GetValue("format")).GetAwaiter();
            //Thread.Sleep(500);

            //ProgressBarWindow.ViewModel.ProgressBarValue = elemInView + 1;
            //ProgressBarWindow.ViewModel.Message = "Export completed!";
            //ExportLog.EndLog();
            //ProgressBarWindow.ViewModel.Action = "Accept";
        }


        private void Border_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
            {
                this.DragMove();
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void Title_Link(object sender, RoutedEventArgs e)
        {
            Hyperlink.Run(Links.everseWebsite);
        }

        private void Leia_Link(object sender, RoutedEventArgs e)
        {
            Hyperlink.Run(Links.leiaWebsite);
        }

        private void TrueFalseToggles(object sender, RoutedEventArgs e)
        {
            System.Windows.Controls.Primitives.ToggleButton button = sender as System.Windows.Controls.Primitives.ToggleButton;
            SettingsConfig.SetValue(button.Name, button.IsChecked.ToString());
        }

        private void RadioButtonClick(object sender, RoutedEventArgs e)
        {
            System.Windows.Controls.RadioButton button = sender as System.Windows.Controls.RadioButton;
            string value = button.Name;
            string key = "compression";
            SettingsConfig.SetValue(key, value);
        }

        private void RadioButtonMaterialsClick(object sender, RoutedEventArgs e)
        {
            System.Windows.Controls.RadioButton button = sender as System.Windows.Controls.RadioButton;
            string value = button.Name;
            string key = "materials";
            SettingsConfig.SetValue(key, value);
        }

        private void RadioButtonFormatClick(object sender, RoutedEventArgs e)
        {
            System.Windows.Controls.RadioButton button = sender as System.Windows.Controls.RadioButton;
            string value = button.Name;
            string key = "format";
            SettingsConfig.SetValue(key, value);
        }

        private void DigitsSliderValueChanged(object sender, RoutedEventArgs e)
        {
            Slider slider = sender as Slider;
            int value = Convert.ToInt32(slider.Value.ToString());
            string key = "digits";
            SettingsConfig.SetValue(key, value.ToString());
        }
    }
}
