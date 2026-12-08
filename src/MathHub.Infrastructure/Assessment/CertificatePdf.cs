using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using MathHub.Infrastructure.Persistence;

namespace MathHub.Infrastructure.Assessment;

// One-page certificate writer: embedded OFL font, Unicode text and fixed safe geometry.
// All user text is hex-encoded; no HTML, scripts, remote resources or executable PDF actions.
public static class CertificatePdf
{
    private sealed record Glyph(int glyph,int width);
    private static byte[] Resource(string name)
    {
        using var stream=typeof(CertificatePdf).Assembly.GetManifestResourceStream("MathHub.Infrastructure.Assessment.Resources."+name)!;
        using var copy=new MemoryStream();stream.CopyTo(copy);return copy.ToArray();
    }
    private static readonly byte[] Font=Resource("GolosText-Regular.ttf");
    private static readonly Dictionary<string,Glyph> Glyphs=JsonSerializer.Deserialize<Dictionary<string,Glyph>>(Resource("GolosText-Regular.json"))!;
    public static byte[] Create(CertificateRow certificate)
    {
        var commands=new StringBuilder("0.99 0.97 0.98 rg 0 0 842 595 re f\n0.74 0.12 0.37 RG 2 w 32 32 778 531 re S\n");
        void Line(string value,double y,int size=18,string color="0.08 0.08 0.09",int maxLines=1)
        {
            while(size>10 && Wrap(value,size,720).Count()>maxLines)size--;
            foreach(var line in Wrap(value,size,720))
            {
                var width=line.Sum(c=>Glyphs.GetValueOrDefault(((int)c).ToString(CultureInfo.InvariantCulture))?.width??600)*size/1000.0;
                var x=Math.Max(60,(842-width)/2);
                var hex=Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(line));
                commands.Append(CultureInfo.InvariantCulture,$"BT /F1 {size} Tf {color} rg {x:0.##} {y:0.##} Td <{hex}> Tj ET\n");y-=size+8;
            }
        }
        Line("MathHub.ua",510,32,"0.74 0.12 0.37");Line("СЕРТИФІКАТ ПРО ЗАВЕРШЕННЯ МОДУЛЯ",462,21);
        Line(certificate.StudentName,405,24,maxLines:2);Line(certificate.ModuleTitle,340,18,maxLines:3);
        Line($"Початковий рейтинг: {certificate.InitialScore} → Підсумковий: {certificate.FinalScore}",250);
        Line($"Приріст: {certificate.FinalScore-certificate.InitialScore:+0;-0;0}     Рівень: {RankPresentation.Ukrainian(certificate.Rank)}",215);
        Line("Дата: "+certificate.IssuedAt.ToString("dd.MM.yyyy",CultureInfo.InvariantCulture),165,15);
        Line("Код перевірки: "+certificate.Code,115,13);Line("Перевірка сертифіката: MathHub → Прогрес → Перевірити сертифікат",85,12);
        var map=new byte[131072];var widths=new StringBuilder();
        foreach(var (key,g) in Glyphs){var code=int.Parse(key,CultureInfo.InvariantCulture);map[2*code]=(byte)(g.glyph>>8);map[2*code+1]=(byte)g.glyph;widths.Append($"{code} [{g.width}] ");}
        var cmap=Encoding.ASCII.GetBytes("/CIDInit /ProcSet findresource begin 12 dict begin begincmap /CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def /CMapName /IdentityUCS def /CMapType 2 def 1 begincodespacerange <0000> <FFFF> endcodespacerange 1 beginbfrange <0000> <FFFF> <0000> endbfrange endcmap CMapName currentdict /CMap defineresource pop end end");
        static byte[] Ascii(string s)=>Encoding.ASCII.GetBytes(s);
        static byte[] Stream(byte[] bytes,string extra="")=>Ascii($"<< /Length {bytes.Length} {extra} >>\nstream\n").Concat(bytes).Concat(Ascii("\nendstream")).ToArray();
        byte[][] objects=[Ascii("<< /Type /Catalog /Pages 2 0 R >>"),Ascii("<< /Type /Pages /Kids [3 0 R] /Count 1 >>"),Ascii("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>"),Stream(Ascii(commands.ToString())),Ascii("<< /Type /Font /Subtype /Type0 /BaseFont /GolosText /Encoding /Identity-H /DescendantFonts [6 0 R] /ToUnicode 10 0 R >>"),Ascii("<< /Type /Font /Subtype /CIDFontType2 /BaseFont /GolosText /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> /FontDescriptor 7 0 R /CIDToGIDMap 9 0 R /DW 600 /W ["+widths+"] >>"),Ascii("<< /Type /FontDescriptor /FontName /GolosText /Flags 32 /FontBBox [-1000 -1000 2000 2000] /ItalicAngle 0 /Ascent 1000 /Descent -250 /CapHeight 750 /StemV 80 /FontFile2 8 0 R >>"),Stream(Font,$"/Length1 {Font.Length}"),Stream(map),Stream(cmap)];
        using var output=new MemoryStream();output.Write(Ascii("%PDF-1.7\n"));var offsets=new List<long>{0};
        for(var i=0;i<objects.Length;i++){offsets.Add(output.Position);output.Write(Ascii($"{i+1} 0 obj\n"));output.Write(objects[i]);output.Write(Ascii("\nendobj\n"));}
        var xref=output.Position;output.Write(Ascii($"xref\n0 {objects.Length+1}\n0000000000 65535 f \n"));foreach(var offset in offsets.Skip(1))output.Write(Ascii($"{offset:0000000000} 00000 n \n"));output.Write(Ascii($"trailer\n<< /Size {objects.Length+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF"));return output.ToArray();
    }
    private static IEnumerable<string> Wrap(string value,int size,int maximum)
    {
        var line="";
        var words=new List<string>();
        foreach(var raw in value.Replace("\r"," ").Replace("\n"," ").Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            var chunk="";
            foreach(var character in raw)
            {
                var proposed=chunk+character;
                if(chunk.Length>0 && proposed.Sum(c=>Glyphs.GetValueOrDefault(((int)c).ToString(CultureInfo.InvariantCulture))?.width??600)*size/1000.0>maximum){words.Add(chunk);chunk="";}
                chunk+=character;
            }
            if(chunk.Length>0)words.Add(chunk);
        }
        foreach(var word in words)
        {
            var next=line.Length==0?word:line+" "+word;
            if(line.Length>0 && next.Sum(c=>Glyphs.GetValueOrDefault(((int)c).ToString(CultureInfo.InvariantCulture))?.width??600)*size/1000.0>maximum){yield return line;line=word;}else line=next;
        }
        if(line.Length>0)yield return line;
    }
}
