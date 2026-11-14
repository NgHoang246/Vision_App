// =============================================================================
// Advanced Script (C#) cho CogToolBlock - dán vào ToolBlock Edit > Script.
// KHÔNG biên dịch cùng phần mềm SmartInspection.
//
// Phán định:  Result = (PMAlign1 có đúng 1 kết quả) && (PMAlign2 có đúng 1 kết quả) && Hole
// Hiển thị :  "Model <Input Model>"  khi 2 PMAlign đều = 1, ngược lại "Model NG"
//             "Hole OK" / "Hole NG", và chữ OK/NG tổng
//
// Cần có trong tab Inputs/Outputs của ToolBlock:
//   Inputs : Model   (String)   - SmartInspection tự gán tên recipe
//   Outputs: Result  (Boolean)  - KHÔNG nối link
//            Message (String)   - KHÔNG nối link
// References: Cognex.VisionPro.PMAlign.dll (có sẵn khi ToolBlock chứa PMAlign)
// =============================================================================
using System;
using System.Drawing;
using Cognex.VisionPro;
using Cognex.VisionPro.ToolBlock;
using Cognex.VisionPro.PMAlign;

public class CogToolBlockAdvancedScript : CogToolBlockAdvancedScriptBase
{
  // ---- Sửa tên cho đúng với ToolBlock của bạn ----
  private const string PmTool1 = "CogPMAlignTool1";
  private const string PmTool2 = "CogPMAlignTool2";
  private const string HoleTool = "Hole";            // ToolBlock con có Output bool "OK" (hoặc FindCircle)
  private const string HoleOutput = "OK";
  // Record gắn graphic: đúng tên trong dropdown LastRun của ToolBlock (bỏ chữ "LastRun.")
  private const string DisplayRecord = "CogFixtureTool1.OutputImage";
  // Chữ đặt theo pixel của chính ảnh hiển thị ("#") -> luôn ở góc trên trái, kể cả ảnh xoay/lật.
  // FontSize tính theo điểm trên màn hình; LineX/LineY/LineStep tính theo pixel ảnh.
  private const double FontSize = 22;
  private const double LineX = 40;
  private const double LineY = 40;
  private const double LineStep = 260;

  private CogToolBlock mToolBlock;
  private CogGraphicCollection mGraphics = new CogGraphicCollection();

  public override bool GroupRun(ref string message, ref CogToolResultConstants result)
  {
    foreach (ICogTool tool in mToolBlock.Tools)
      mToolBlock.RunTool(tool, ref message, ref result);

    mGraphics.Clear();

    // ---- PMAlign ----
    CogPMAlignTool pm1 = mToolBlock.Tools[PmTool1] as CogPMAlignTool;
    CogPMAlignTool pm2 = mToolBlock.Tools[PmTool2] as CogPMAlignTool;
    int count1 = PmCount(pm1);
    int count2 = PmCount(pm2);
    bool modelOk = count1 == 1 && count2 == 1;
    AddPmGraphics(pm1);
    AddPmGraphics(pm2);

    // ---- Hole ----
    bool hole = HoleFound();

    // ---- Kết quả ----
    bool ok = modelOk && hole;
    string model = InputString("Model");
    string modelText = modelOk ? "Model " + model : "Model NG";

    AddLabel(LineX, LineY, ok ? "OK" : "NG", ok, FontSize * 1.6);
    AddLabel(LineX, LineY + LineStep * 1.3, modelText, modelOk, FontSize);
    AddLabel(LineX, LineY + LineStep * 2.3, hole ? "Hole OK" : "Hole NG", hole, FontSize);
    AddLabel(LineX, LineY + LineStep * 3.3, string.Format("PM1={0}  PM2={1}", count1, count2), modelOk, FontSize * 0.7);

    SetOutput("Result", ok);
    SetOutput("Message", modelText + (hole ? "" : "; Hole NG"));
    return false;
  }

  private static int PmCount(CogPMAlignTool pm)
  {
    return pm != null && pm.Results != null ? pm.Results.Count : 0;
  }

  private void AddPmGraphics(CogPMAlignTool pm)
  {
    if (pm == null || pm.Results == null) return;
    for (int i = 0; i < pm.Results.Count; i++)
    {
      CogCompositeShape g = pm.Results[i].CreateResultGraphics(
        CogPMAlignResultGraphicConstants.MatchRegion | CogPMAlignResultGraphicConstants.Origin);
      g.Color = pm.Results.Count == 1 ? CogColorConstants.Green : CogColorConstants.Red;
      g.SelectedSpaceName = AbsoluteSpace(g.SelectedSpaceName, pm.InputImage);
      mGraphics.Add(g);
    }
  }

  // Graphic tạo theo hệ toạ độ "." của ảnh tool đã chạy. Đổi sang tên tuyệt đối (VD "@", "@\Fixture")
  // để khi gắn vào ảnh khác (ảnh output của Fixture) vẫn vẽ đúng vị trí.
  private static string AbsoluteSpace(string space, ICogImage toolImage)
  {
    if (toolImage == null || string.IsNullOrEmpty(toolImage.SelectedSpaceName)) return space;
    string baseSpace = toolImage.SelectedSpaceName;
    if (string.IsNullOrEmpty(space) || space == ".") return baseSpace;
    if (space.StartsWith(".\\")) return baseSpace.TrimEnd('\\') + space.Substring(1);
    return space;   // đã là tên tuyệt đối (bắt đầu bằng "@")
  }

  // Lỗ tròn: FindCircle tìm được đường tròn.
  // Đọc qua reflection nên script không cần reference Cognex.VisionPro.Caliper.dll
  private bool HoleFound()
  {
    if (!mToolBlock.Tools.Contains(HoleTool)) return false;
    object fc = mToolBlock.Tools[HoleTool];

    // ToolBlock con: đọc Output bool (mặc định "OK"); graphic do ToolBlock con tự vẽ
    CogToolBlock sub = fc as CogToolBlock;
    if (sub != null)
    {
      for (int i = 0; i < sub.Outputs.Count; i++)
        if (sub.Outputs[i].Name == HoleOutput)
          return sub.Outputs[i].Value is bool && (bool)sub.Outputs[i].Value;
      return false;
    }

    // FindCircle: tìm được đường tròn
    System.Reflection.PropertyInfo resultsProp = fc.GetType().GetProperty("Results");
    object results = resultsProp == null ? null : resultsProp.GetValue(fc, null);
    if (results == null) return false;
    System.Reflection.MethodInfo getCircle = results.GetType().GetMethod("GetCircle", Type.EmptyTypes);
    CogCircle c = getCircle == null ? null : getCircle.Invoke(results, null) as CogCircle;
    if (c == null) return false;
    c.Color = CogColorConstants.Green;
    c.LineWidthInScreenPixels = 3;
    System.Reflection.PropertyInfo imgProp = fc.GetType().GetProperty("InputImage");
    ICogImage fcImage = imgProp == null ? null : imgProp.GetValue(fc, null) as ICogImage;
    c.SelectedSpaceName = AbsoluteSpace(c.SelectedSpaceName, fcImage);
    mGraphics.Add(c);
    return true;
    // Muốn giới hạn bán kính: return c.Radius >= 40 && c.Radius <= 60;
  }

  private string InputString(string name)
  {
    for (int i = 0; i < mToolBlock.Inputs.Count; i++)
      if (mToolBlock.Inputs[i].Name == name && mToolBlock.Inputs[i].Value != null)
        return mToolBlock.Inputs[i].Value.ToString();
    return "";
  }

  private void SetOutput(string name, object value)
  {
    for (int i = 0; i < mToolBlock.Outputs.Count; i++)
      if (mToolBlock.Outputs[i].Name == name) { mToolBlock.Outputs[i].Value = value; return; }
  }

  private void AddLabel(double x, double y, string text, bool ok, double size)
  {
    CogGraphicLabel lb = new CogGraphicLabel();
    lb.SelectedSpaceName = "#";   // pixel của chính ảnh hiển thị (gốc ở góc trên trái)
    lb.SetXYText(x, y, text);
    lb.Font = new Font("Arial", (float)size, FontStyle.Bold);
    lb.Color = ok ? CogColorConstants.Green : CogColorConstants.Red;
    lb.BackgroundColor = CogColorConstants.Black;
    lb.Alignment = CogGraphicLabelAlignmentConstants.TopLeft;
    mGraphics.Add(lb);
  }

  public override void ModifyLastRunRecord(ICogRecord lastRecord)
  {
    foreach (ICogGraphic g in mGraphics)
      mToolBlock.AddGraphicToRunRecord(g, lastRecord, DisplayRecord, "script");
  }

  public override void ModifyCurrentRunRecord(ICogRecord currentRecord) { }

  public override void Initialize(Cognex.VisionPro.ToolGroup.CogToolGroup host)
  {
    base.Initialize(host);
    mToolBlock = (CogToolBlock)host;
  }
}
