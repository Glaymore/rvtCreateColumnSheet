using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using rvtCreateColumnSheet.Views;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace rvtCreateColumnSheet.Models
{
    public class RevitModel
    {
        #region Properties

        private UIDocument uidoc = null;
        private Document doc = null;

        private string _commandName;

        private DateTime _dateTime;

        private const string _titleBlockFamilyName = "020_Основная надпись_Форма 3";
        private const string _viewSectionFamilyTypeName = "Разрез_Без номера листа";
        private const string _sectionViewportTypeName = "Разрез_Номер вида";
        private const string _viewViewportTypeName = "Заголовок на листе";
        private const string _scheduleGrouping = "10_ИСХОДНЫЕ";
        private const string _viewSectionTemplateName = "41 - КолоннаПилон - Арм - Сечение - N";
        private const string _view3DTemplateName = "41 - КолоннаПилон - Арм - 3D";

        private const string _familyLibraryPath = @"P:\0000_BIM\06_Библиотека\02_КР";

        private const string _rebarConnectionFamilyName = "070_Схема сопряжения с хомутом";
        private const string _rebarPlacementFamilyName = "070_Схема установки шпилек";
        private const string _symbolTableFamilyName = "076_УО_Таблица";
        private const string _jointSymbolFamilyName = "076_УО_Рабочий шов бетонирования";
        private const string _emptySymbolFamilyName = "076_УО_Пустое";


        private const string _rebarSchedule = "10_Арм_Детали_На 1 конструкцию";
        private const string _rebarSketchSchedule = "10_Арм_Ведомость деталей";
        private const string _rebarValumeSchedule = "10_Арм_ВРС";
        private const string _materialSchedule = "10_Опл_Ведомость материалов";

        private readonly Guid _par_ADSK_DrawingSet = new Guid("e1b06433-f527-403c-8986-af9a01e6be7f");
        private readonly Guid _par_DOGMA_SectionNumber = new Guid("4bd4aeb3-1c70-496a-94d1-c759837040a9");
        private readonly Guid _par_DOGMA_FloorNumber = new Guid("c8269be8-3a20-43da-a175-2e2beacc61af");
        private readonly Guid _par_DOGMA_N123 = new Guid("c0fb1136-7306-4929-838a-ae7700204ae1");
        private readonly Guid _par_DOGMA_DrawingSet = new Guid("67821da4-ad7f-4eae-857d-75b5067d9b17");
        private readonly Guid _par_ADSK_Grouping = new Guid("3de5f1a4-d560-4fa8-a74f-25d250fb3401");
        private readonly Guid _par_ADSK_StructureMark = new Guid("5d369dfb-17a2-4ae2-a1a1-bdfc33ba7405");

        private const string _par_ADSK_DrawingSet_Name = "ADSK_Комплект чертежей";
        private const string _par_ADSK_StructureMark_Name = "ADSK_Марка конструкции";
        private const string _par_DOGMA_SectionNumber_Name = "DOGMA_СекцияНомер";
        private const string _par_DOGMA_FloorNumber_Name = "DOGMA_ЭтажНомер";
        private const string _par_DOGMA_N123_Name = "DOGMA_N123";

        private const string _filter_IncluedInSchedule_Name = "ВклВСпецификацию";
        private const string _filter_StructureMark_Name = "Фильтр_МаркаКонструкции";
        private const string _filter_Mark_Name = "Марка";

        private Options _geometryOptions = new Options();

        private List<string> _errors = new List<string>();

        #endregion


        #region Initialization methods

        public RevitModel(UIApplication uiapp, string commandName)
        {
            uidoc = uiapp.ActiveUIDocument;
            doc = uidoc.Document;

            _commandName = commandName;

            _dateTime = DateTime.Now;
        }


        public HostElement GetHostElement()
        {
            HostElement hostElement = null;

            new MessageWindow(_commandName, "Выберите колонну или пилон!").ShowDialog();

            try
            {
                Reference pickElement = uidoc.Selection.PickObject(ObjectType.Element, new HostElementFilter(), "Выбор элемента:");

                if (pickElement != null)
                {
                    Element element = doc.GetElement(pickElement.ElementId);
                    if (element != null)
                    {
                        _geometryOptions.DetailLevel = ViewDetailLevel.Fine;

                        Solid solid = GetSolids(element).FirstOrDefault();

                        hostElement = new HostElement(element, solid);
                    }
                }
            }
            catch { }
            return hostElement;
        }


        class HostElementFilter : ISelectionFilter
        {
            public bool AllowElement(Element e)
            {
                if (e.Category != null)
                {
                    BuiltInCategory builtInCategory = e.Category.BuiltInCategory;

                    return builtInCategory == BuiltInCategory.OST_Walls || builtInCategory == BuiltInCategory.OST_StructuralColumns;
                }
                return false;
            }
            public bool AllowReference(Reference r, XYZ p)
            {
                return false;
            }
        }


        public bool CheckHostElement(HostElement hostElement)
        {
            string errorMessage = string.Empty;

            if (string.IsNullOrEmpty(hostElement.Mark))
            {
                errorMessage += $"\n'Марка'";
            }

            if (string.IsNullOrEmpty(hostElement.DrawingSet))
            {
                errorMessage += $"\n'{_par_ADSK_DrawingSet_Name}'";
            }

            if (hostElement.N123 < 1)
            {
                errorMessage += $"\n'{_par_DOGMA_N123_Name}'";
            }

            if (!string.IsNullOrEmpty(errorMessage))
            {
                new MessageWindow(_commandName, "Заполните:" + errorMessage).ShowDialog();
                return false;
            }
            return true;
        }

        #endregion

        #region Get data methods

        public List<FamilySymbol> GetTitleBlocks()
        {
            return new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_TitleBlocks)
                .WhereElementIsElementType()
                .Cast<FamilySymbol>()
                .Where(x => x.FamilyName.Equals(_titleBlockFamilyName))
                .ToList();
        }


        private ElementId GetTitleBlockId(List<FamilySymbol> titleBlocks, string drawingSet)
        {
            FamilySymbol titleBlock = titleBlocks.FirstOrDefault(tb => tb.Name.Equals(drawingSet));

            if (titleBlock == null)
            {
                titleBlock = titleBlocks.FirstOrDefault().Duplicate(drawingSet) as FamilySymbol;

                titleBlock.LookupParameter("стадияП").Set(0);
            }
            return titleBlock.Id;
        }


        private ElementId GetViewSectionFamilyTypeId()
        {
            List<ViewFamilyType> viewFamilyTypes =
                new FilteredElementCollector(doc)
                .OfClass(typeof(ViewFamilyType))
                .Cast<ViewFamilyType>()
                .Where(t => t.ViewFamily == ViewFamily.Section)
                .ToList();

            ElementId viewFamilyTypeId = viewFamilyTypes?.FirstOrDefault(t => t.Name == _viewSectionFamilyTypeName)?.Id;

            if (viewFamilyTypeId == null || viewFamilyTypeId == ElementId.InvalidElementId)
            {
                _errors.Add($"Не удалось найти тип вида '{_viewSectionFamilyTypeName}'. Применен тип по умолчанию.");
                return viewFamilyTypes.FirstOrDefault().Id;
            }
            return viewFamilyTypeId;
        }


        private List<View> GetViewTemplates()
        {
            return new FilteredElementCollector(doc)
                .OfClass(typeof(View))
                .Cast<View>()
                .Where(v => v.IsTemplate)
                .ToList();
        }


        private ElementId GetViewTemplateId(List<View> viewTemplates, string viewTemplateName)
        {
            ElementId viewTemplateId = viewTemplates?.FirstOrDefault(v => v.Name == viewTemplateName)?.Id;

            if (viewTemplateId == null || viewTemplateId == ElementId.InvalidElementId)
            {
                _errors.Add($"Не удалось найти шаблон вида '{viewTemplateName}'. Шаблон не применен.");
                return ElementId.InvalidElementId;
            }
            return viewTemplateId;
        }


        private List<ViewSchedule> GetTemplateSchedules()
        {
            return new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_Schedules)
                .Cast<ViewSchedule>()
                .Where(vs => vs.get_Parameter(_par_ADSK_Grouping).AsString() == _scheduleGrouping)
                .ToList();
        }


        private ViewSchedule GetViewSchedule(List<ViewSchedule> viewSchedules, string templateScheduleName)
        {
            ViewSchedule templateSchedule = null;

            int version = 0;

            Regex regex = new Regex(@"_v(\d+)", RegexOptions.Compiled);

            foreach (ViewSchedule schedule in viewSchedules)
            {
                string name = schedule.Name;

                if (name.StartsWith(templateScheduleName))
                {
                    Match match = regex.Match(name);
                    if (match.Success)
                    {
                        int currentVersion = int.Parse(match.Groups[1].Value);

                        if (currentVersion > version)
                        {
                            templateSchedule = schedule;
                            version = currentVersion;
                        }
                    }
                }
            }

            if (templateSchedule == null)
            {
                _errors.Add($"Не удалось найти базовую спецификацию '{templateScheduleName}'.");
            }
            return templateSchedule;
        }


        private List<Family> GetAnnotationFamilies()
        {
            return new FilteredElementCollector(doc)
                .OfClass(typeof(Family))
                .Cast<Family>()
                .Where(f => f.FamilyCategory.BuiltInCategory == BuiltInCategory.OST_GenericAnnotation)
                .ToList();
        }


        private FamilySymbol GetAnnotationFamilySymbol(List<Family> annotationFamilies, string familyName)
        {
            Family family = annotationFamilies.FirstOrDefault(f => f.Name.Equals(familyName));

            if (family == null)
            {
                if (!Directory.Exists(_familyLibraryPath))
                {
                    _errors.Add($"Для загрузки семейства '{familyName}' не удалось получить путь к библиотеке '{_familyLibraryPath}'.");
                    return null;
                }

                string familyPrefix = familyName.Substring(0, 3);

                string familyFolderPath = Directory.GetDirectories(_familyLibraryPath).FirstOrDefault(f => Path.GetFileName(f).StartsWith(familyPrefix, StringComparison.OrdinalIgnoreCase));

                if (string.IsNullOrEmpty(familyFolderPath) || !Directory.Exists(_familyLibraryPath))
                {
                    _errors.Add($"Для загрузки семейства '{familyName}' не удалось получить путь к целевой папке.");
                    return null;
                }

                string familyPath = Directory.GetFiles(familyFolderPath).FirstOrDefault(f => Path.GetFileName(f) == familyName + ".rfa");

                if (string.IsNullOrEmpty(familyPath) || !File.Exists(familyPath))
                {
                    _errors.Add($"Не удалось найти семейство '{familyName}' в целевой папке '{familyFolderPath}'.");
                    return null;
                }

                if (!doc.LoadFamily(familyPath, out family))
                {
                    _errors.Add($"Не удалось загрузить семейство '{familyName}' из папки '{familyFolderPath}'.");
                    return null;
                }
            }
            return doc.GetElement(family?.GetFamilySymbolIds()?.FirstOrDefault()) as FamilySymbol;
        }


        private IList<Element> GetRebars()
        {
            return new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_Rebar)
                .WhereElementIsNotElementType()
                .ToElements();
        }


        private List<Solid> GetSolids(Element element)
        {
            List<Solid> solids = new List<Solid>();

            GeometryElement geometryElement = element.get_Geometry(_geometryOptions);

            foreach (GeometryObject geometryObject in geometryElement)
            {
                if (geometryObject is Solid)
                {
                    Solid solid = (Solid)geometryObject;
                    if (solid != null && solid.Volume > 0)
                    {
                        solids.Add(solid);
                    }
                }
                else if (geometryObject is GeometryInstance)
                {
                    GeometryInstance geometryInstance = geometryObject as GeometryInstance;
                    GeometryElement instanceGeometryElement = geometryInstance.GetSymbolGeometry();
                    foreach (GeometryObject instanceGeometryObject in instanceGeometryElement)
                    {
                        if (instanceGeometryObject is Solid)
                        {
                            Solid solid = (Solid)instanceGeometryObject;
                            if (solid != null && solid.Volume > 0)
                            {
                                solids.Add(solid);
                            }
                        }
                    }
                }
            }
            return solids;
        }


        private bool HasGeometryIntersect(Solid hostSolid, Element rebarElement)
        {
            if (hostSolid != null)
            {
                List<Solid> rebarSolids = GetSolids(rebarElement);

                foreach (Solid rebarSolid in rebarSolids)
                {
                    Solid intersection = BooleanOperationsUtils.ExecuteBooleanOperation(hostSolid, rebarSolid, BooleanOperationsType.Intersect);

                    if (intersection != null && intersection.Volume > 1e-9)
                    {
                        return true;
                    }
                }
            }
            return false;
        }


        private bool IsHostConteinRebar(HostElement hostElement, Element rebarElement)
        {
            if (rebarElement is Rebar rebar)
            {
                return rebar.GetHostId() == hostElement.Id;
            }
            else if (rebarElement is RebarInSystem rebarInSystem)
            {
                return rebarInSystem.GetHostId() == hostElement.Id;
            }
            else if (rebarElement?.get_Parameter(_par_ADSK_StructureMark)?.AsString() == hostElement.Mark)
            {
                return HasGeometryIntersect(hostElement.Solid, rebarElement);
            }
            return false;
        }


        private List<Element> GetHostRebar(HostElement hostElement)
        {
            return GetRebars().Where(r => IsHostConteinRebar(hostElement, r)).ToList();
        }


        public static BoundingBoxXYZ GetCommonBoundingBox(List<Element> elements, View view)
        {
            if (elements == null || !elements.Any())
            {
                return null;
            }

            double minX = double.MaxValue;
            double minY = double.MaxValue;
            double minZ = double.MaxValue;
            double maxX = double.MinValue;
            double maxY = double.MinValue;
            double maxZ = double.MinValue;

            bool hasValidBounds = false;

            Transform viewTransform = view.CropBox.Transform;

            foreach (Element element in elements)
            {
                BoundingBoxXYZ boundingBox = element.get_BoundingBox(view);

                if (boundingBox == null)
                {
                    continue;
                }

                boundingBox.Min = viewTransform.Inverse.OfPoint(boundingBox.Min);
                boundingBox.Max = viewTransform.Inverse.OfPoint(boundingBox.Max);

                minX = Math.Min(minX, boundingBox.Min.X);
                minY = Math.Min(minY, boundingBox.Min.Y);
                minZ = Math.Min(minZ, boundingBox.Min.Z);

                maxX = Math.Max(maxX, boundingBox.Max.X);
                maxY = Math.Max(maxY, boundingBox.Max.Y);
                maxZ = Math.Max(maxZ, boundingBox.Max.Z);

                hasValidBounds = true;
            }

            if (!hasValidBounds)
            {
                return null;
            }

            BoundingBoxXYZ commonBoundingBox = new BoundingBoxXYZ();
            //commonBoundingBox.Min = viewTransform.Inverse.OfPoint(new XYZ(minX, minY, minZ));
            //commonBoundingBox.Max = viewTransform.Inverse.OfPoint(new XYZ(maxX, maxY, maxZ));
            commonBoundingBox.Min = new XYZ(minX, minY, minZ);
            commonBoundingBox.Max = new XYZ(maxX, maxY, maxZ);

            return commonBoundingBox;
        }

        #endregion

        #region Set value methods

        private void SetViewName(View view, string name, int attempt = 0)
        {
            if (attempt > 10)
                return;

            try
            {
                view.Name = name + (attempt == 0 ? string.Empty : $"_({attempt})");
            }
            catch
            {
                SetViewName(view, name, attempt + 1);
            }
        }


        private bool SetParameterValue(Element element, BuiltInParameter builtInParameter, string value)
        {
            return true;
        }

        #endregion

        #region View creation methods

        private ViewSheet CreateViewSheet(HostElement hostElement, ElementId titleBlockId)
        {
            try
            {
                ViewSheet viewSheet = ViewSheet.Create(doc, titleBlockId);

                viewSheet.get_Parameter(_par_DOGMA_DrawingSet)?.Set(hostElement.DrawingSet);

                viewSheet.Name = $"{hostElement.StructuralType} {hostElement.Mark}";

                return viewSheet;
            }
            catch
            {
                _errors.Add("Не удалось создать лист!");
                return null;
            }
        }


        private ViewSection CreateViewSection(ElementId viewFamilyTypeId, BoundingBoxXYZ sectionBoundingBox, ElementId viewTemplateId, HostElement hostElement, string viewPrefix, string viewSuffix)
        {
            try
            {
                ViewSection viewSection = ViewSection.CreateSection(doc, viewFamilyTypeId, sectionBoundingBox);

                viewSection.Scale = 20;
                viewSection.DetailLevel = ViewDetailLevel.Fine;
                viewSection.get_Parameter(BuiltInParameter.VIEWER_CROP_REGION).Set(1);
                viewSection.get_Parameter(BuiltInParameter.VIEWER_CROP_REGION_VISIBLE).Set(1);
                viewSection.get_Parameter(BuiltInParameter.VIEWER_ANNOTATION_CROP_ACTIVE).Set(0);
                viewSection.get_Parameter(BuiltInParameter.VIEW_DESCRIPTION).Set($"{hostElement.StructuralType}_{hostElement.Mark}");
                viewSection.get_Parameter(_par_ADSK_DrawingSet)?.Set(hostElement.DrawingSet);
                viewSection.get_Parameter(_par_ADSK_Grouping)?.Set("40_РД");
                viewSection.ViewTemplateId = viewTemplateId;

                doc.Regenerate();

                viewSection.ViewTemplateId = ElementId.InvalidElementId;
                viewSection.AreAnnotationCategoriesHidden = true;

                SetViewName(viewSection, viewPrefix + viewSuffix);

                return viewSection;
            }
            catch
            {
                _errors.Add($"Не удалось создать вид '{viewPrefix + viewSuffix}'!");
                return null;
            }
        }


        private View3D CreateView3D(BoundingBoxXYZ sectionBoundingBox, ElementId viewTemplateId, HostElement hostElement, string viewPrefix, string viewSuffix)
        {
            try
            {
                ElementId viewFamilyTypeId =
                    new FilteredElementCollector(doc)
                    .OfClass(typeof(ViewFamilyType))
                    .Cast<ViewFamilyType>()
                    .FirstOrDefault(t => t.ViewFamily == ViewFamily.ThreeDimensional)
                    ?.Id;

                View3D view3D = View3D.CreateIsometric(doc, viewFamilyTypeId);

                view3D.SetSectionBox(sectionBoundingBox);

                view3D.Scale = 10;
                view3D.DetailLevel = ViewDetailLevel.Fine;
                view3D.get_Parameter(BuiltInParameter.VIEWER_CROP_REGION).Set(0);
                view3D.get_Parameter(BuiltInParameter.VIEWER_CROP_REGION_VISIBLE).Set(0);
                view3D.get_Parameter(BuiltInParameter.VIEWER_ANNOTATION_CROP_ACTIVE).Set(0);
                view3D.get_Parameter(BuiltInParameter.VIEWER_MODEL_CLIP_BOX_ACTIVE).Set(1);
                view3D.get_Parameter(BuiltInParameter.VIEW_DESCRIPTION).Set("3D-вид установки горизонтальных стержней");
                view3D.get_Parameter(_par_ADSK_DrawingSet)?.Set(hostElement.DrawingSet);
                view3D.get_Parameter(_par_ADSK_Grouping)?.Set("40_РД");
                view3D.ViewTemplateId = viewTemplateId;

                doc.Regenerate();

                SetViewName(view3D, viewPrefix + viewSuffix);

                return view3D;
            }
            catch
            {
                _errors.Add($"Не удалось создать 3D-вид '3D-вид установки горизонтальных стержней'!");
                return null;
            }
        }


        private void ResetViewBoundingBox(View view, List<Element> rebars, double offset)
        {
            BoundingBoxXYZ viewBoundingBox = view.CropBox;

            BoundingBoxXYZ rebarBoundingBox = GetCommonBoundingBox(rebars, view);

            BoundingBoxXYZ newBoundingBox = new BoundingBoxXYZ();

            if (rebarBoundingBox == null)
            {
                newBoundingBox.Min =
                    new XYZ(
                        viewBoundingBox.Min.X - offset,
                        viewBoundingBox.Min.Y - offset,
                        viewBoundingBox.Min.Z
                        );
                newBoundingBox.Max =
                    new XYZ(
                        viewBoundingBox.Max.X + offset,
                        viewBoundingBox.Max.Y + offset,
                        viewBoundingBox.Max.Z
                        );
            }
            else
            {
                newBoundingBox.Min =
                    new XYZ(
                        Math.Min(viewBoundingBox.Min.X, rebarBoundingBox.Min.X) - offset,
                        Math.Min(viewBoundingBox.Min.Y, rebarBoundingBox.Min.Y) - offset,
                        viewBoundingBox.Min.Z
                        );
                newBoundingBox.Max =
                    new XYZ(
                        Math.Max(viewBoundingBox.Max.X, rebarBoundingBox.Max.X) + offset,
                        Math.Max(viewBoundingBox.Max.Y, rebarBoundingBox.Max.Y) + offset,
                        viewBoundingBox.Max.Z
                        );
            }

            view.CropBox = newBoundingBox;
        }



        private ViewSchedule CreateViewSchedule(ViewSchedule templateSchedule, HostElement hostElement)
        {
            try
            {
                if (templateSchedule == null)
                {
                    return null;
                }

                ViewSchedule schedule = doc.GetElement(templateSchedule.Duplicate(ViewDuplicateOption.Duplicate)) as ViewSchedule;

                string scheduleName = $"40_{hostElement.DrawingSet}_С{hostElement.SectionNumber}_{templateSchedule.Name.Substring(3)}";

                SetViewName(schedule, scheduleName);

                schedule.get_Parameter(_par_ADSK_Grouping).Set("40_РД");
                schedule.get_Parameter(_par_ADSK_DrawingSet).Set($"40_{hostElement.DrawingSet}");

                ScheduleDefinition scheduleDefinition = schedule.Definition;

                IList<ScheduleFilter> filters = scheduleDefinition.GetFilters();

                for (int i = 0; i < filters.Count; i++)
                {
                    ScheduleField field = scheduleDefinition.GetField(filters[i].FieldId);

                    string fieldName = scheduleDefinition.GetField(filters[i].FieldId).GetName();

                    switch (fieldName)
                    {
                        case _filter_IncluedInSchedule_Name:
                            filters[i].FilterType = ScheduleFilterType.Equal;
                            filters[i].SetValue(1);
                            scheduleDefinition.SetFilter(i, filters[i]);
                            break;
                        case _par_ADSK_DrawingSet_Name:
                            filters[i].FilterType = ScheduleFilterType.Equal;
                            filters[i].SetValue(hostElement.DrawingSet);
                            scheduleDefinition.SetFilter(i, filters[i]);
                            break;
                        case _par_ADSK_StructureMark_Name:
                            filters[i].FilterType = ScheduleFilterType.Equal;
                            filters[i].SetValue(hostElement.Mark);
                            scheduleDefinition.SetFilter(i, filters[i]);
                            break;
                        case _filter_StructureMark_Name:
                            filters[i].FilterType = ScheduleFilterType.Equal;
                            filters[i].SetValue(hostElement.Mark);
                            scheduleDefinition.SetFilter(i, filters[i]);
                            break;
                        case _filter_Mark_Name:
                            filters[i].FilterType = ScheduleFilterType.Equal;
                            filters[i].SetValue(hostElement.Mark);
                            scheduleDefinition.SetFilter(i, filters[i]);
                            break;
                        case _par_DOGMA_SectionNumber_Name:
                            filters[i].FilterType = ScheduleFilterType.Equal;
                            filters[i].SetValue(hostElement.SectionNumber);
                            scheduleDefinition.SetFilter(i, filters[i]);
                            break;
                        case _par_DOGMA_FloorNumber_Name:
                            filters[i].FilterType = ScheduleFilterType.Equal;
                            filters[i].SetValue(hostElement.FloorNumber);
                            scheduleDefinition.SetFilter(i, filters[i]);
                            break;
                        default:
                            break;
                    }
                }

                schedule.Definition.ShowTitle = true;
                schedule.Definition.ShowHeaders = true;

                if (templateSchedule.Name.Contains(_materialSchedule))
                {
                    schedule.Definition.ShowTitle = false;
                }

                if (templateSchedule.Name.Contains(_rebarValumeSchedule))
                {
                    HideFields(schedule);
                }

                return schedule;
            }
            catch
            {
                _errors.Add($"Не удалось создать спецификацию на основе '{templateSchedule.Name}'");
                return null;
            }
        }


        public void HideFields(ViewSchedule schedule)
        {
            bool showTitleState = schedule.Definition.ShowTitle;
            bool showHeadersState = schedule.Definition.ShowHeaders;

            int fieldCount = schedule.Definition.GetFieldCount();

            int startFieldIndex = 0;
            int endFieldIndex = 0;

            int startColumnNumber = 0;

            for (int fieldIndex = 0; fieldIndex < fieldCount; fieldIndex++)
            {
                ScheduleField field = schedule.Definition.GetField(fieldIndex);

                string fieldName = field.GetName();

                if (startFieldIndex == 0)
                {
                    if (fieldName.StartsWith("Арм_") || fieldName.StartsWith("ЗД_") || fieldName.StartsWith("B"))
                    {
                        startFieldIndex = fieldIndex;
                        break;
                    }
                    else
                    {
                        if (!field.IsHidden)
                        {
                            startColumnNumber++;
                        }
                    }
                }
            }

            for (int fieldIndex = startFieldIndex; fieldIndex < fieldCount; fieldIndex++)
            {
                ScheduleField field = schedule.Definition.GetField(fieldIndex);

                string fieldName = field.GetName();

                if (fieldName.Contains("онец") && fieldName.Contains("пецификац"))
                {
                    endFieldIndex = fieldIndex;
                    field.IsHidden = true;
                    break;
                }
                else
                {
                    field.IsHidden = false;
                }
            }

            for (int fieldIndex = endFieldIndex; fieldIndex < fieldCount; fieldIndex++)
            {
                schedule.Definition.GetField(fieldIndex).IsHidden = true;
            }

            schedule.Definition.ShowTitle = false;
            schedule.Definition.ShowHeaders = false;

            int rowCount = schedule.GetTableData().GetSectionData(SectionType.Body).NumberOfRows;

            NumberFormatInfo formatInfo = new NumberFormatInfo();
            formatInfo.NumberDecimalSeparator = ",";

            for (int fieldIndex = startFieldIndex; fieldIndex < endFieldIndex; fieldIndex++)
            {
                ScheduleField field = schedule.Definition.GetField(fieldIndex);
                string fieldName = field.GetName();

                field.IsHidden = true;

                for (int row = 0; row < rowCount; row++)
                {
                    string cell = schedule.GetCellText(SectionType.Body, row, startColumnNumber);

                    if (double.TryParse(cell, NumberStyles.Any, formatInfo, out double result))
                    {
                        if (result > 0)
                        {
                            field.IsHidden = false;
                            break;
                        }
                    }
                }
                startColumnNumber++;
            }

            schedule.Definition.ShowTitle = showTitleState;
            schedule.Definition.ShowHeaders = showHeadersState;
        }


        private Viewport PlaceView(ViewSheet viewSheet, View view, string viewNumber, string viewportTypeName)
        {
            if (viewSheet == null || view == null)
            {
                return null;
            }

            Viewport viewport = null;

            try
            {
                viewport = Viewport.Create(doc, viewSheet.Id, view.Id, XYZ.Zero);
            }
            catch { }

            if (viewport == null)
            {
                _errors.Add($"Не удалось разместить вид '{view.Name}' на лист '{viewSheet.Name}'.");
                return null;
            }

            viewport.get_Parameter(BuiltInParameter.VIEWPORT_DETAIL_NUMBER).Set(viewNumber);

            ElementId viewportTypeId = viewport.GetValidTypes()?.FirstOrDefault(t => doc.GetElement(t).Name == viewportTypeName);

            if (viewportTypeId == null)
            {
                _errors.Add($"Не удалось найти тип видового экрана '{viewportTypeName}' для вида '{view.Name}'.");
                return viewport;
            }

            viewport.ChangeTypeId(viewportTypeId);

            return viewport;

        }


        private ScheduleSheetInstance PlaceSchedule(ViewSheet viewSheet, ViewSchedule schedule)
        {
            if (viewSheet == null || schedule == null)
            {
                return null;
            }

            ScheduleSheetInstance scheduleSheetInstance = null;

            try
            {
                scheduleSheetInstance = ScheduleSheetInstance.Create(doc, viewSheet.Id, schedule.Id, XYZ.Zero);
            }
            catch { }

            if (scheduleSheetInstance == null)
            {
                _errors.Add($"Не удалось разместить спецификацию '{schedule.Name}' на лист '{viewSheet.Name}'.");
                return null;
            }

            return scheduleSheetInstance;
        }


        private AnnotationSymbol PlaceAnnotationSymbol(ViewSheet viewSheet, FamilySymbol familySymbol)
        {
            if (viewSheet == null || familySymbol == null)
            {
                return null;
            }

            AnnotationSymbol annotationSymbol = null;

            try
            {
                annotationSymbol = doc.Create.NewFamilyInstance(XYZ.Zero, familySymbol, viewSheet) as AnnotationSymbol;
            }
            catch { }

            if (annotationSymbol == null)
            {
                _errors.Add($"Не удалось разместить обозначение '{familySymbol.Name}' на лист '{viewSheet.Name}'.");
                return null;
            }
            return annotationSymbol;
        }


        private void OverrideViewSheet(ViewSheet viewSheet, List<Viewport> viewports, List<ScheduleSheetInstance> scheduleSheetInstances, List<AnnotationSymbol> annotationSymbols)
        {
            if (viewSheet == null)
            {
                return;
            }

            doc.Regenerate();

            double availableWidth = 0;
            double availableHeight = 0;

            Dictionary<string, (double Width, double Height)> sheetElements = new Dictionary<string, (double, double)>(8);

            for (int i = 0; i < 5; i++)
            {
                double viewWidth = 0;
                double viewHeight = 0;

                Viewport viewport = viewports[i];

                if (viewport != null)
                {
                    Outline outline = viewport.GetBoxOutline();

                    XYZ centerPoint = (outline.MinimumPoint + outline.MaximumPoint) / 2;

                    ElementTransformUtils.MoveElement(doc, viewport.Id, XYZ.Zero - centerPoint);

                    outline = viewport.GetBoxOutline();

                    viewWidth = outline.MaximumPoint.X - outline.MinimumPoint.X;
                    viewHeight = outline.MaximumPoint.Y - outline.MinimumPoint.Y;

                    viewport.LabelOffset = new XYZ(viewWidth / 2, viewHeight + 10 / 304.8, 0);

                    viewWidth -= 0.02;
                    viewHeight -= 0.02;
                }
                sheetElements.Add("view" + (i + 1), (viewWidth, viewHeight));
            }

            for (int i = 0; i < 4; i++)
            {
                double viewWidth = 0;
                double viewHeight = 0;

                ScheduleSheetInstance scheduleSheetInstance = scheduleSheetInstances[i];

                if (scheduleSheetInstance != null)
                {
                    ViewSchedule schedule = doc.GetElement(scheduleSheetInstance.ScheduleId) as ViewSchedule;

                    viewWidth = schedule.GetTableData().Width;
                    ScheduleHeightsOnSheet heightsOnSheet = schedule.GetScheduleHeightsOnSheet();
                    viewHeight = heightsOnSheet.TitleHeight + heightsOnSheet.ColumnHeaderHeight + heightsOnSheet.GetBodyRowHeights().Sum();
                }
                sheetElements.Add("schedule" + (i + 1), (viewWidth, viewHeight));
            }

            for (int i = 0; i < 3; i++)
            {
                double symbolWidth = 0;
                double symbolHeight = 0;

                AnnotationSymbol annotationSymbol = annotationSymbols[i];

                if (annotationSymbol != null)
                {
                    BoundingBoxXYZ boundingBox = annotationSymbol.get_BoundingBox(viewSheet);

                    XYZ centerPoint = (boundingBox.Min + boundingBox.Max) / 2;

                    ElementTransformUtils.MoveElement(doc, annotationSymbol.Id, XYZ.Zero - centerPoint);

                    boundingBox = annotationSymbol.get_BoundingBox(viewSheet);

                    symbolWidth = boundingBox.Max.X - boundingBox.Min.X;
                    symbolHeight = boundingBox.Max.Y - boundingBox.Min.Y;
                }
                sheetElements.Add("annotation" + (i + 1), (symbolWidth, symbolHeight));
            }


            availableWidth =
                (15 + 20 + 20 + 10 + 15) / 304.8
                + sheetElements["view" + 1].Width
                + sheetElements["view" + 2].Width
                + new[] { sheetElements["view" + 3].Width, sheetElements["view" + 4].Width, sheetElements["view" + 5].Width }.Max()
                + new[] { sheetElements["schedule" + 4].Width, sheetElements["annotation" + 2].Width, sheetElements["annotation" + 3].Width }.Max()
                + new[] { sheetElements["schedule" + 1].Width, sheetElements["schedule" + 2].Width, sheetElements["schedule" + 3].Width, sheetElements["annotation" + 1].Width }.Max();

            availableHeight = new[]
            {
                sheetElements["view" + 1].Height + 30/ 304.8,
                sheetElements["view" + 2].Height + 30/ 304.8,
                sheetElements["view" + 3].Height + sheetElements["view" + 4].Height + sheetElements["view" + 5].Height + 60/ 304.8,
                sheetElements["schedule" + 4].Height + sheetElements["annotation" + 2].Height + sheetElements["annotation" + 3].Height + 30/ 304.8,
                sheetElements["schedule" + 1].Height + sheetElements["schedule" + 2].Height + sheetElements["schedule" + 3].Height + sheetElements["annotation" + 1].Height + 150 /304.8
            }.Max();

            FamilyInstance sheetTitleBlock = new FilteredElementCollector(doc, viewSheet.Id).OfCategory(BuiltInCategory.OST_TitleBlocks).FirstElement() as FamilyInstance;

            SetSheetSize(sheetTitleBlock, availableWidth, availableHeight);

            doc.Regenerate();

            BoundingBoxXYZ sheetTitleBlockBoundingBox = sheetTitleBlock.get_BoundingBox(viewSheet);

            if (viewports[0] != null)
            {
                ElementTransformUtils.MoveElement(
                    doc,
                    viewports[0].Id,
                    new XYZ(
                        sheetTitleBlockBoundingBox.Min.X
                        + sheetElements["view" + 1].Width / 2
                        + 35 / 304.8,

                        sheetTitleBlockBoundingBox.Max.Y / 2,

                        0
                        )
                    );
            }

            if (viewports[1] != null)
            {
                ElementTransformUtils.MoveElement(
                doc,
                viewports[1].Id,
                new XYZ(
                    sheetTitleBlockBoundingBox.Min.X
                    + sheetElements["view" + 1].Width
                    + sheetElements["view" + 2].Width / 2
                    + 55 / 304.8,

                    sheetTitleBlockBoundingBox.Max.Y / 2,

                    0
                    )
                );
            }

            if (viewports[2] != null)
            {
                ElementTransformUtils.MoveElement(
                doc,
                viewports[2].Id,
                new XYZ(
                    sheetTitleBlockBoundingBox.Min.X
                    + sheetElements["view" + 1].Width
                    + sheetElements["view" + 2].Width
                    + new[] { sheetElements["view" + 3].Width, sheetElements["view" + 4].Width, sheetElements["view" + 5].Width }.Max() / 2
                    + 75 / 304.8,

                    sheetTitleBlockBoundingBox.Max.Y / 2
                    - (sheetElements["view" + 3].Height + sheetElements["view" + 4].Height + sheetElements["view" + 5].Height + 60 / 304.8) / 2
                    + sheetElements["view" + 4].Height
                    + sheetElements["view" + 5].Height
                    + sheetElements["view" + 3].Height / 2
                    + 40 / 304.8,

                    0
                    )
                );
            }

            if (viewports[3] != null)
            {
                ElementTransformUtils.MoveElement(
                doc,
                viewports[3].Id,
                new XYZ(
                    sheetTitleBlockBoundingBox.Min.X
                    + sheetElements["view" + 1].Width
                    + sheetElements["view" + 2].Width
                    + new[] { sheetElements["view" + 3].Width, sheetElements["view" + 4].Width, sheetElements["view" + 5].Width }.Max() / 2
                    + 75 / 304.8,

                    sheetTitleBlockBoundingBox.Max.Y / 2
                    - (sheetElements["view" + 3].Height + sheetElements["view" + 4].Height + sheetElements["view" + 5].Height + 60 / 304.8) / 2
                    + sheetElements["view" + 5].Height
                    + sheetElements["view" + 4].Height / 2
                    + 20 / 304.8,

                    0
                    )
                );
            }

            if (viewports[4] != null)
            {
                ElementTransformUtils.MoveElement(
                doc,
                viewports[4].Id,
                new XYZ(
                    sheetTitleBlockBoundingBox.Min.X
                    + sheetElements["view" + 1].Width
                    + sheetElements["view" + 2].Width
                    + new[] { sheetElements["view" + 3].Width, sheetElements["view" + 4].Width, sheetElements["view" + 5].Width }.Max() / 2
                    + 75 / 304.8,

                    sheetTitleBlockBoundingBox.Max.Y / 2
                    - (sheetElements["view" + 3].Height + sheetElements["view" + 4].Height + sheetElements["view" + 5].Height + 60 / 304.8) / 2
                    + sheetElements["view" + 5].Height / 2,

                    0
                    )
                );
            }

            if (scheduleSheetInstances[0] != null)
            {
                ElementTransformUtils.MoveElement(
                doc,
                scheduleSheetInstances[0].Id,
                new XYZ(
                    sheetTitleBlockBoundingBox.Max.X
                    - sheetElements["schedule" + 1].Width
                    - 5 / 304.8,

                    sheetTitleBlockBoundingBox.Max.Y
                    - 5 / 304.8,

                    0
                    )
                );
            }

            if (scheduleSheetInstances[1] != null)
            {
                ElementTransformUtils.MoveElement(
                doc,
                scheduleSheetInstances[1].Id,
                new XYZ(
                    sheetTitleBlockBoundingBox.Max.X
                    - sheetElements["schedule" + 2].Width
                    - 5 / 304.8,

                    sheetTitleBlockBoundingBox.Max.Y
                    - sheetElements["schedule" + 1].Height
                    - 5 / 304.8,

                    0
                    )
                );
            }

            if (scheduleSheetInstances[2] != null)
            {
                ElementTransformUtils.MoveElement(
                doc,
                scheduleSheetInstances[2].Id,
                new XYZ(
                    sheetTitleBlockBoundingBox.Max.X
                    - sheetElements["schedule" + 3].Width
                    - 5 / 304.8,

                    sheetTitleBlockBoundingBox.Max.Y
                    - sheetElements["schedule" + 1].Height
                    - sheetElements["schedule" + 2].Height
                    - 25 / 304.8,

                    0
                    )
                );
            }

            if (scheduleSheetInstances[3] != null)
            {
                ElementTransformUtils.MoveElement(
                doc,
                scheduleSheetInstances[3].Id,
                new XYZ(
                    sheetTitleBlockBoundingBox.Max.X
                    - sheetElements["schedule" + 1].Width
                    - sheetElements["schedule" + 4].Width
                    - 20 / 304.8,

                    sheetTitleBlockBoundingBox.Max.Y
                    - 5 / 304.8,

                    0
                    )
                );
            }

            if (annotationSymbols[0] != null)
            {
                ElementTransformUtils.MoveElement(
                    doc,
                    annotationSymbols[0].Id,
                    new XYZ(
                        sheetTitleBlockBoundingBox.Max.X
                        - sheetElements["annotation" + 1].Width / 2
                        - 10 / 304.8,

                        sheetTitleBlockBoundingBox.Min.Y
                        + sheetElements["annotation" + 1].Height / 2
                        + 120 / 304.8,

                        0
                        )
                    );
            }

            if (annotationSymbols[1] != null)
            {
                ElementTransformUtils.MoveElement(
                    doc,
                    annotationSymbols[1].Id,
                    new XYZ(
                        sheetTitleBlockBoundingBox.Max.X
                        - new[] { sheetElements["schedule" + 1].Width, sheetElements["schedule" + 2].Width, sheetElements["schedule" + 3].Width, sheetElements["annotation" + 1].Width }.Max()
                        - sheetElements["annotation" + 2].Width / 2
                        - 20 / 304.8,

                        sheetTitleBlockBoundingBox.Max.Y
                        - sheetElements["schedule" + 4].Height
                        - sheetElements["annotation" + 2].Height / 2
                        - 20 / 304.8,

                        0
                        )
                    );
            }

            if (annotationSymbols[2] != null)
            {
                ElementTransformUtils.MoveElement(
                    doc,
                    annotationSymbols[2].Id,
                    new XYZ(
                        sheetTitleBlockBoundingBox.Max.X
                        - sheetElements["annotation" + 3].Width / 2
                        - 200 / 304.8,

                        sheetTitleBlockBoundingBox.Min.Y
                        + sheetElements["annotation" + 3].Height / 2
                        + 10 / 304.8,

                        0
                        )
                    );
            }

        }


        private void SetSheetSize(FamilyInstance sheetTitleBlock, double availableWidth, double availableHeight)
        {
            Dictionary<(int Format, int Factor), (double Width, double Height)> paperSizes = new Dictionary<(int, int), (double, double)>
            {
                { (0, 1), (1164 / 304.8, 831 / 304.8) },
                { (1, 1), (816 / 304.8, 584 / 304.8) },
                { (2, 1), (569 / 304.8, 410 / 304.8) },
                { (3, 2), (866 / 304.8, 410 / 304.8) }
            };

            var suitableFormat = paperSizes
                .Where(paper =>
                    (paper.Value.Width >= availableWidth && paper.Value.Height >= availableHeight) ||
                    (paper.Value.Height >= availableWidth && paper.Value.Width >= availableHeight))
                .OrderBy(paper => paper.Value.Width * paper.Value.Height)
                .FirstOrDefault();

            sheetTitleBlock.LookupParameter("А")?.Set(suitableFormat.Key.Format);
            sheetTitleBlock.LookupParameter("х")?.Set(suitableFormat.Key.Factor);
            sheetTitleBlock.LookupParameter("книжный")?.Set(suitableFormat.Value.Width >= availableWidth && suitableFormat.Value.Height >= availableHeight ? 0 : 1);
        }


        public void CreateColumnSheet(HostElement hostElement)
        {
            ViewSheet viewSheet = null;

            using (Transaction transaction = new Transaction(Command.doc, "Test"))
            {
                transaction.Start();

                List<FamilySymbol> titleBlocks = GetTitleBlocks();

                if (!titleBlocks.Any())
                {
                    new MessageWindow(_commandName, $"В проекте не найдено семейство основной надписи '{_titleBlockFamilyName}'!\nЗагрузите семейство из библиотеки!").ShowDialog();
                    return;
                }

                ElementId titleBlockId = GetTitleBlockId(titleBlocks, hostElement.DrawingSet);

                viewSheet = CreateViewSheet(hostElement, titleBlockId);

                List<View> viewSections = new List<View>(4);

                List<Viewport> viewports = new List<Viewport>(5);

                ElementId viewFamilyTypeId = GetViewSectionFamilyTypeId();

                List<View> viewTemplates = GetViewTemplates();

                ElementId viewSectionTemplateId = GetViewTemplateId(viewTemplates, _viewSectionTemplateName + hostElement.N123);

                Level level = doc.GetElement(hostElement.Element.LevelId) as Level;

                string viewPrefix = $"40_{hostElement.DrawingSet}_С{hostElement.SectionNumber}_{string.Format("{0:+0.000;-0.000;0.000}", Math.Round(level.Elevation * 304.8 / 1000, 3))}_{hostElement.Mark}_";

                double minX = -hostElement.Width / 2;
                double minY = -hostElement.Thickness / 2;
                double minZ = 0;
                double maxX = hostElement.Width / 2;
                double maxY = hostElement.Thickness / 2;
                double maxZ = hostElement.Height + 300 / 304.8;

                BoundingBoxXYZ sectionBoundingBox = new BoundingBoxXYZ();

                Transform sectionTransform = Transform.Identity;
                sectionTransform.Origin = hostElement.Transform.Origin;

                sectionTransform.BasisX = hostElement.Transform.BasisY.Negate();
                sectionTransform.BasisY = hostElement.Transform.BasisZ;
                sectionTransform.BasisZ = hostElement.Transform.BasisX.Negate();

                sectionBoundingBox.Transform = sectionTransform;
                sectionBoundingBox.Min = new XYZ(minY, minZ, minX);
                sectionBoundingBox.Max = new XYZ(maxY, maxZ, maxX);

                View view = CreateViewSection(viewFamilyTypeId, sectionBoundingBox, viewSectionTemplateId, hostElement, viewPrefix, "Разрез 1-1");

                viewSections.Add(view);
                viewports.Add(PlaceView(viewSheet, view, "1", _sectionViewportTypeName));


                view = null;

                sectionTransform.BasisX = hostElement.Transform.BasisX.Negate();
                sectionTransform.BasisY = hostElement.Transform.BasisZ;
                sectionTransform.BasisZ = hostElement.Transform.BasisY;

                sectionBoundingBox.Transform = sectionTransform;
                sectionBoundingBox.Min = new XYZ(minX, minZ, minY);
                sectionBoundingBox.Max = new XYZ(maxX, maxZ, maxY);

                view = CreateViewSection(viewFamilyTypeId, sectionBoundingBox, viewSectionTemplateId, hostElement, viewPrefix, "Разрез 2-2");

                viewSections.Add(view);
                viewports.Add(PlaceView(viewSheet, view, "2", _sectionViewportTypeName));


                view = null;

                sectionTransform.BasisX = hostElement.Transform.BasisX.Negate();
                sectionTransform.BasisY = hostElement.Transform.BasisY;
                sectionTransform.BasisZ = hostElement.Transform.BasisZ.Negate();

                sectionBoundingBox.Transform = sectionTransform;
                sectionBoundingBox.Min = new XYZ(minX, minY, -500 / 304.8);
                sectionBoundingBox.Max = new XYZ(maxX, maxY, 0);

                view = CreateViewSection(viewFamilyTypeId, sectionBoundingBox, viewSectionTemplateId, hostElement, viewPrefix, "Сечение а-а");

                viewSections.Add(view);
                viewports.Add(PlaceView(viewSheet, view, "а", _sectionViewportTypeName));


                view = null;

                sectionBoundingBox.Min = new XYZ(minX, minY, -maxZ);
                sectionBoundingBox.Max = new XYZ(maxX, maxY, -maxZ + 320 / 304.8);

                view = CreateViewSection(viewFamilyTypeId, sectionBoundingBox, viewSectionTemplateId, hostElement, viewPrefix, "Сечение б-б");

                viewSections.Add(view);
                viewports.Add(PlaceView(viewSheet, view, "б", _sectionViewportTypeName));


                view = null;

                ElementId view3DTemplateId = GetViewTemplateId(viewTemplates, _view3DTemplateName);

                sectionBoundingBox.Transform = hostElement.BoundingBox.Transform;
                sectionBoundingBox.Min = new XYZ(hostElement.BoundingBox.Min.X, hostElement.BoundingBox.Min.Y, hostElement.BoundingBox.Min.Z + hostElement.Height / 3);
                sectionBoundingBox.Max = new XYZ(hostElement.BoundingBox.Max.X, hostElement.BoundingBox.Max.Y, hostElement.BoundingBox.Max.Z - hostElement.Height / 3);

                view = CreateView3D(sectionBoundingBox, view3DTemplateId, hostElement, viewPrefix, "3D");

                viewports.Add(PlaceView(viewSheet, view, "3D", _viewViewportTypeName));


                List<Element> rebarElements = GetHostRebar(hostElement);

                double offset = 200 / 304.8;

                foreach (View viewSection in viewSections)
                {
                    ResetViewBoundingBox(viewSection, rebarElements, offset);
                }


                List<ViewSchedule> templateSchedules = GetTemplateSchedules();

                List<ViewSchedule> schedules = new List<ViewSchedule>()
                {
                    CreateViewSchedule(GetViewSchedule(templateSchedules, _rebarSchedule), hostElement),
                    CreateViewSchedule(GetViewSchedule(templateSchedules, _materialSchedule), hostElement),
                    CreateViewSchedule(GetViewSchedule(templateSchedules, _rebarValumeSchedule), hostElement),
                    CreateViewSchedule(GetViewSchedule(templateSchedules, _rebarSketchSchedule), hostElement),
                };


                List<ScheduleSheetInstance> scheduleSheetInstances = new List<ScheduleSheetInstance>(4);

                foreach (ViewSchedule schedule in schedules)
                {
                    scheduleSheetInstances.Add(PlaceSchedule(viewSheet, schedule));
                }


                List<Family> families = GetAnnotationFamilies();

                List<FamilySymbol> annotationFamilySymbols = new List<FamilySymbol>()
                {
                    GetAnnotationFamilySymbol(families, _rebarConnectionFamilyName),
                    GetAnnotationFamilySymbol(families, _rebarPlacementFamilyName),
                    GetAnnotationFamilySymbol(families, _symbolTableFamilyName)
                };

                List<AnnotationSymbol> annotationSymbols = new List<AnnotationSymbol>(3);

                foreach (FamilySymbol annotationFamilySymbol in annotationFamilySymbols)
                {
                    annotationSymbols.Add(PlaceAnnotationSymbol(viewSheet, annotationFamilySymbol));
                }

                annotationSymbols[2]?.LookupParameter("УО_1_Метка")?.Set(GetAnnotationFamilySymbol(families, _jointSymbolFamilyName)?.Id);

                FamilySymbol emptySymbol = GetAnnotationFamilySymbol(families, _emptySymbolFamilyName);

                if (emptySymbol != null)
                {
                    for (int i = 2; i < 8; i++)
                    {
                        annotationSymbols[2]?.LookupParameter($"УО_{i}_Метка")?.Set(emptySymbol?.Id);
                    }
                }


                OverrideViewSheet(viewSheet, viewports, scheduleSheetInstances, annotationSymbols);

                foreach (View viewSection in viewSections)
                {
                    if (viewSection != null)
                    {
                        viewSection.ViewTemplateId = viewSectionTemplateId;
                    }
                }

                transaction.Commit();
            }

            if (viewSheet != null)
            {
                uidoc.ActiveView = viewSheet;
            }

            if (_errors.Any())
            {
                StringBuilder sb = new StringBuilder();

                sb.AppendLine("Отчет об ошибках при создании листа пилона/колонны.");
                sb.AppendLine();
                sb.AppendLine($"Имя пользователя: {Environment.UserName}");
                sb.AppendLine($"Время запуска плагина: {_dateTime.ToString("dd.MM.yyyy HH:mm:ss")}");
                sb.AppendLine($"Модель: {doc.Title}");
                sb.AppendLine($"Основа: {hostElement.Id}");
                sb.AppendLine();
                sb.AppendLine("ОШИБКИ:");
                sb.AppendLine();

                foreach (string error in _errors)
                {
                    sb.AppendLine(error);
                    sb.AppendLine();
                }

                string tempPath = Path.GetTempPath();
                string tempFile = Path.Combine(tempPath, $"Отчет_Создать лист пилона-колонны_{_dateTime: yyyyMMdd_HHmmss}");
                File.WriteAllText(tempFile, sb.ToString());
                Process.Start("notepad.exe", tempFile);
            }
        }

        #endregion












    }
}

