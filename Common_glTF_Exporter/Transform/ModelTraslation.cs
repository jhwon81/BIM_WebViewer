namespace Common_glTF_Exporter
{
    using System.Collections.Generic;
    using Autodesk.Revit.DB;
    using Common_glTF_Exporter.Utils;
    using Revit_glTF_Exporter;

    public static class ModelTraslation
    {
        public static List<float> GetPointToRelocate(Document doc, double scale, Preferences preferences)
        {

            if (preferences.relocateTo0)
            {
                List<Element> elementsOnActiveView = new List<Element>();
                if (doc.IsFamilyDocument)
                {
                    elementsOnActiveView = Collectors.AllVisibleElementsByViewRfa(doc, doc.ActiveView);
                }
                else
                {
                    elementsOnActiveView = Collectors.AllVisibleElementsByActiveView(doc, doc.ActiveView);
                }

                var bb = Util.GetElementsBoundingBox(doc.ActiveView, elementsOnActiveView);

                if (preferences.flipAxis)
                {
                    double pointX = -scale * ((bb.Min.X + bb.Max.X) / 2);
                    double pointy = -scale * bb.Min.Z;
                    double pointz = -scale * ((bb.Min.Y + bb.Max.Y) / 2);
                    return new List<float> { (float)pointX, (float)pointy, -(float)pointz };
                }
                else
                {
                    double pointX = -scale * ((bb.Min.X + bb.Max.X) / 2);
                    double pointy = -scale * ((bb.Min.Z + bb.Max.Z) / 2);
                    double pointz = -scale * bb.Min.Y;
                    return new List<float> { (float)pointX, (float)pointz, (float)pointy };
                }
            }

            return new List<float> { 0, 0, 0 };
        }

        public static List<float> GetPointToRelocate(Document doc, View view, double scale, Preferences preferences)
        {

            if (preferences.relocateTo0)
            {
                List<Element> elementsOnActiveView = new List<Element>();
                if (doc.IsFamilyDocument)
                {
                    elementsOnActiveView = Collectors.AllVisibleElementsByViewRfa(doc, view);
                }
                else
                {
                    elementsOnActiveView = Collectors.AllVisibleElementsByView(doc, view);
                }

                var bb = Util.GetElementsBoundingBox(view, elementsOnActiveView);

                if (preferences.flipAxis)
                {
                    double pointX = -scale * ((bb.Min.X + bb.Max.X) / 2);
                    double pointy = -scale * bb.Min.Z;
                    double pointz = -scale * ((bb.Min.Y + bb.Max.Y) / 2);
                    return new List<float> { (float)pointX, (float)pointy, -(float)pointz };
                }
                else
                {
                    double pointX = -scale * ((bb.Min.X + bb.Max.X) / 2);
                    double pointy = -scale * ((bb.Min.Z + bb.Max.Z) / 2);
                    double pointz = -scale * bb.Min.Y;
                    return new List<float> { (float)pointX, (float)pointz, (float)pointy };
                }
            }

            return new List<float> { 0, 0, 0 };
        }
    }
}
