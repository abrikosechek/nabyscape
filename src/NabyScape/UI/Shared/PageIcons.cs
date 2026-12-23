using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace NabyScape;

// Solid, rounded glyphs for the open island's page switcher. All share one 24px canvas so their weight matches.
// Geometry uses the even-odd rule: a shape drawn inside another is a cut-out.
internal static class PageIcons
{
    internal static readonly Dictionary<string,string> Paths=new()
    {
        ["media"]="M9,5.5 Q9,4.2 10.3,3.9 L18.6,2.1 Q21,1.7 21,4 L21,16 A3.5,3.5 0 1 1 18.5,12.65 L18.5,7.5 11.5,9 11.5,18 A3.5,3.5 0 1 1 9,14.65 Z",
        ["volume"]="M2,9.5 Q2,8 3.5,8 H7 L11.5,4 Q13.5,2.7 13.5,5 V19 Q13.5,21.3 11.5,20 L7,16 H3.5 Q2,16 2,14.5 Z M16,8 Q17.2,7 18.4,8.2 Q21.8,12 18.4,15.8 Q17.2,17 16,16 Q15,14.8 16.1,13.8 Q17.8,12 16.1,10.2 Q15,9.2 16,8 Z",
        ["brightness"]="M12,6.8 A5.2,5.2 0 1 1 11.99,6.8 Z M10.8,2.2 Q10.8,1 12,1 Q13.2,1 13.2,2.2 V3.8 Q13.2,5 12,5 Q10.8,5 10.8,3.8 Z M10.8,20.2 Q10.8,19 12,19 Q13.2,19 13.2,20.2 V21.8 Q13.2,23 12,23 Q10.8,23 10.8,21.8 Z M2.2,10.8 H3.8 Q5,10.8 5,12 Q5,13.2 3.8,13.2 H2.2 Q1,13.2 1,12 Q1,10.8 2.2,10.8 Z M20.2,10.8 H21.8 Q23,10.8 23,12 Q23,13.2 21.8,13.2 H20.2 Q19,13.2 19,12 Q19,10.8 20.2,10.8 Z M5.2,3.8 A1.4,1.4 0 1 1 5.19,3.8 Z M18.8,3.8 A1.4,1.4 0 1 1 18.79,3.8 Z M5.2,17.4 A1.4,1.4 0 1 1 5.19,17.4 Z M18.8,17.4 A1.4,1.4 0 1 1 18.79,17.4 Z",
        ["timer"]="M6,2 H18 A1.6,1.6 0 0 1 18,5.2 H17.5 C17.5,9 15.5,10.5 14,12 C15.5,13.5 17.5,15 17.5,18.8 H18 A1.6,1.6 0 0 1 18,22 H6 A1.6,1.6 0 0 1 6,18.8 H6.5 C6.5,15 8.5,13.5 10,12 C8.5,10.5 6.5,9 6.5,5.2 H6 A1.6,1.6 0 0 1 6,2 Z",
        ["focus"]="M13,2.5 A9.8,9.8 0 1 0 21.5,16.5 A8.2,8.2 0 0 1 13,2.5 Z",
        ["stopwatch"]="M9.5,1 H14.5 A1.4,1.4 0 0 1 14.5,3.8 H9.5 A1.4,1.4 0 0 1 9.5,1 Z M12,4.8 A8.8,8.8 0 1 1 11.99,4.8 Z M10.8,9 Q12,7.6 13.2,9 V14 Q12,15.4 10.8,14 Z",
        ["clock"]="M12,2 A10,10 0 1 1 11.99,2 Z M10.8,7 Q12,5.6 13.2,7 V11.4 L16.2,13.4 Q17.2,14.8 15.6,15.8 L10.8,13 Z",
        ["calendar"]="M5,3.8 H19 Q22,3.8 22,6.8 V8.8 H2 V6.8 Q2,3.8 5,3.8 Z M2,10.8 H22 V19 Q22,22 19,22 H5 Q2,22 2,19 Z M6,1.5 H9 V3.8 H6 Z M15,1.5 H18 V3.8 H15 Z",
        ["notes"]="M6,2 H14 L21,9 V19 Q21,22 18,22 H6 Q3,22 3,19 V5 Q3,2 6,2 Z M7,11.5 H17 V14 H7 Z M7,16 H14 V18.5 H7 Z",
        ["files"]="M2,6.5 Q2,3.8 4.7,3.8 H8.8 Q10,3.8 10.8,4.7 L12.4,6.5 H19.3 Q22,6.5 22,9.2 V17.5 Q22,20.2 19.3,20.2 H4.7 Q2,20.2 2,17.5 Z",
        ["system"]="M7,4.5 H17 Q19.5,4.5 19.5,7 V17 Q19.5,19.5 17,19.5 H7 Q4.5,19.5 4.5,17 V7 Q4.5,4.5 7,4.5 Z M9,9 H15 V15 H9 Z M8,1.5 H10.5 V4.5 H8 Z M13.5,1.5 H16 V4.5 H13.5 Z M8,19.5 H10.5 V22.5 H8 Z M13.5,19.5 H16 V22.5 H13.5 Z M1.5,8 H4.5 V10.5 H1.5 Z M1.5,13.5 H4.5 V16 H1.5 Z M19.5,8 H22.5 V10.5 H19.5 Z M19.5,13.5 H22.5 V16 H19.5 Z",
        ["clips"]="M8,4 H6.8 Q4,4 4,6.8 V19.2 Q4,22 6.8,22 H17.2 Q20,22 20,19.2 V6.8 Q20,4 17.2,4 H16 V6.2 Q16,7.5 14.7,7.5 H9.3 Q8,7.5 8,6.2 Z M9.8,1.5 H14.2 Q16,1.5 16,3.3 V5.5 H8 V3.3 Q8,1.5 9.8,1.5 Z",
        ["tasks"]="M6.5,2.5 H17.5 Q21.5,2.5 21.5,6.5 V17.5 Q21.5,21.5 17.5,21.5 H6.5 Q2.5,21.5 2.5,17.5 V6.5 Q2.5,2.5 6.5,2.5 Z M6.2,12.5 L8.6,10.1 10.8,12.3 15.6,7.5 18,9.9 10.8,17.1 Z",
        ["weather"]="M7,20 A5.2,5.2 0 0 1 6,9.7 A6.3,6.3 0 0 1 18,9.3 A5.4,5.4 0 0 1 17.5,20 Z",
        ["battery"]="M4,6.5 H17 Q20,6.5 20,9.5 V14.5 Q20,17.5 17,17.5 H4 Q1,17.5 1,14.5 V9.5 Q1,6.5 4,6.5 Z M21,9.5 Q23.5,9.8 23.5,12 Q23.5,14.2 21,14.5 Z",
        ["shortcuts"]="M4.5,2.5 H8.5 Q10.5,2.5 10.5,4.5 V8.5 Q10.5,10.5 8.5,10.5 H4.5 Q2.5,10.5 2.5,8.5 V4.5 Q2.5,2.5 4.5,2.5 Z M15.5,2.5 H19.5 Q21.5,2.5 21.5,4.5 V8.5 Q21.5,10.5 19.5,10.5 H15.5 Q13.5,10.5 13.5,8.5 V4.5 Q13.5,2.5 15.5,2.5 Z M4.5,13.5 H8.5 Q10.5,13.5 10.5,15.5 V19.5 Q10.5,21.5 8.5,21.5 H4.5 Q2.5,21.5 2.5,19.5 V15.5 Q2.5,13.5 4.5,13.5 Z M15.5,13.5 H19.5 Q21.5,13.5 21.5,15.5 V19.5 Q21.5,21.5 19.5,21.5 H15.5 Q13.5,21.5 13.5,19.5 V15.5 Q13.5,13.5 15.5,13.5 Z",
        ["awake"]="M3,9 H17 V9.5 H18 A4,4 0 0 1 18,17.5 H16 Q14,21.5 10,21.5 Q3,21.5 3,14.5 Z M17,12 V15 H18 A1.5,1.5 0 0 0 18,12 Z M6,3 A1.2,1.2 0 0 1 8.4,3 V6 A1.2,1.2 0 0 1 6,6 Z M11.4,3 A1.2,1.2 0 0 1 13.8,3 V6 A1.2,1.2 0 0 1 11.4,6 Z",
        ["links"]="M6.5,2.5 H17.5 Q21.5,2.5 21.5,6.5 V17.5 Q21.5,21.5 17.5,21.5 H6.5 Q2.5,21.5 2.5,17.5 V6.5 Q2.5,2.5 6.5,2.5 Z M9,6.8 H17.2 V15 H14.4 V11.6 L8.8,17.2 6.8,15.2 12.4,9.6 H9 Z",
        ["power"]="M10.6,3 Q10.6,1.6 12,1.6 Q13.4,1.6 13.4,3 V11 Q13.4,12.4 12,12.4 Q10.6,12.4 10.6,11 Z M7.2,4.6 Q8.5,4 9.2,5.2 Q9.9,6.5 8.7,7.2 A6.4,6.4 0 1 0 15.3,7.2 Q14.1,6.5 14.8,5.2 Q15.5,4 16.8,4.6 A9.4,9.4 0 1 1 7.2,4.6 Z"
    };
    private static readonly Dictionary<string,Geometry> geometries=new();
    internal static FrameworkElement Create(string id,double size)
    {
        if(!geometries.TryGetValue(id,out var geometry)){geometry=Geometry.Parse(Paths[id]);geometry.Freeze();geometries[id]=geometry;}
        var path=new Path{Data=geometry,Fill=Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White};
        var canvas=new Canvas{Width=24,Height=24};canvas.Children.Add(path);
        return new Viewbox{Width=size,Height=size,Child=canvas,IsHitTestVisible=false};
    }
}
