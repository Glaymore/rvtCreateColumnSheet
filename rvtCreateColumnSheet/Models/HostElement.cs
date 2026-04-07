using Autodesk.Revit.DB;
using System;

namespace rvtCreateColumnSheet.Models
{
    public class HostElement
    {
        private static readonly Guid _par_ADSK_DrawingSet = new Guid("e1b06433-f527-403c-8986-af9a01e6be7f");
        private static readonly Guid _par_DOGMA_SectionNumber = new Guid("4bd4aeb3-1c70-496a-94d1-c759837040a9");
        private static readonly Guid _par_DOGMA_FloorNumber = new Guid("c8269be8-3a20-43da-a175-2e2beacc61af");
        private static readonly Guid _par_DOGMA_N123 = new Guid("c0fb1136-7306-4929-838a-ae7700204ae1");
        private static readonly Guid _par_ADSK_Width = new Guid("8f2e4f93-9472-4941-a65d-0ac468fd6a5d");
        private static readonly Guid _par_ADSK_Thickness = new Guid("293f055d-6939-4611-87b7-9a50d0c1f50e");
        private static readonly Guid _par_ADSK_Height = new Guid("da753fe3-ecfa-465b-9a2c-02f55d0c2ff1");



        public Element Element { get; set; }
        public ElementId Id { get; set; }
        public Solid Solid { get; set; }
        public Transform Transform { get; set; }
        public BoundingBoxXYZ BoundingBox { get; set; }
        public string StructuralType { get; set; }
        public double Thickness { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public string Mark { get; set; }
        public string DrawingSet { get; set; }
        public double SectionNumber { get; set; }
        public double FloorNumber { get; set; }
        public double N123 { get; set; }



        public HostElement(Element element, Solid solid)
        {
            Element = element;

            Id = element.Id;

            Solid = solid;

            if (element is Wall wall)
            {
                StructuralType = "Пилон";

                LocationCurve curve = wall.Location as LocationCurve;

                Transform = curve.Curve.ComputeDerivatives(0.5, true);

                Thickness = wall.WallType.get_Parameter(BuiltInParameter.WALL_ATTR_WIDTH_PARAM).AsDouble();

                Width = wall.get_Parameter(BuiltInParameter.CURVE_ELEM_LENGTH).AsDouble();
            }
            else
            {
                StructuralType = "Колонна";

                Transform = (element as Instance).GetTransform();

                FamilySymbol columnType = (element as FamilyInstance).Symbol;

                double firstDimensions = columnType?.get_Parameter(_par_ADSK_Width)?.AsDouble() ?? 0;

                double secondDimensions = columnType?.get_Parameter(_par_ADSK_Thickness)?.AsDouble() ?? 0;

                Thickness = Math.Min(firstDimensions, secondDimensions);

                Width = Math.Max(firstDimensions, secondDimensions);
            }

            BoundingBox = element.get_BoundingBox(null);

            Height = BoundingBox.Max.Z - BoundingBox.Min.Z;

            Transform.Origin = new XYZ(Transform.Origin.X, Transform.Origin.Y, BoundingBox.Min.Z);

            if (Transform.BasisX.X < 0)
            {
                Transform.BasisX = Transform.BasisX.Negate().Normalize();
            }
            else
            {
                Transform.BasisX = Transform.BasisX.Normalize();
            }

            Transform.BasisY = XYZ.BasisZ.CrossProduct(Transform.BasisX);

            Transform.BasisZ = XYZ.BasisZ;

            StructuralType = element is Wall ? "Пилон" : "Колонна";

            Mark = element.get_Parameter(BuiltInParameter.DOOR_NUMBER)?.AsString();

            DrawingSet = element?.get_Parameter(_par_ADSK_DrawingSet)?.AsString();

            SectionNumber = element.get_Parameter(_par_DOGMA_SectionNumber)?.AsDouble() ?? 0;

            FloorNumber = element.get_Parameter(_par_DOGMA_FloorNumber)?.AsDouble() ?? 0;

            N123 = element.get_Parameter(_par_DOGMA_N123)?.AsDouble() ?? 0;
        }

    }
}
