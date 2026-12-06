using System.IO.Compression;
using System.Xml;
using static MathHub.Infrastructure.Integration.IntegrationService;
namespace MathHub.Infrastructure.Integration;
public static class FileValidation
{
    public static string ContentType(string name, byte[] bytes)
    {
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if(extension==".pdf" && bytes.AsSpan().StartsWith("%PDF-"u8)) return "application/pdf";
        if(extension==".png" && bytes.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10})) return "image/png";
        if(extension is ".jpg" or ".jpeg" && bytes.Length>3 && bytes[0]==255 && bytes[1]==216 && bytes[2]==255) return "image/jpeg";
        if(extension==".docx")
        {
            try {
                using var stream=new MemoryStream(bytes); using var zip=new ZipArchive(stream,ZipArchiveMode.Read);
                if(zip.Entries.Count>2000 || zip.Entries.Sum(x=>x.Length)>40*1024*1024 || zip.Entries.Any(x=>x.FullName.Contains("..")||x.FullName.Contains("vbaProject",StringComparison.OrdinalIgnoreCase))) throw Error("Недопустима структура DOCX.");
                if(zip.GetEntry("[Content_Types].xml") is null || zip.GetEntry("word/document.xml") is not {} document) throw Error("Це не документ DOCX.");
                using var content=document.Open(); using var reader=XmlReader.Create(content,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=40*1024*1024});
                reader.MoveToContent();if(reader.LocalName!="document" || reader.NamespaceURI!="http://schemas.openxmlformats.org/wordprocessingml/2006/main") throw Error("DOCX не містить коректного документа.");
                // Validate the entire XML, not only the opening element.
                while (reader.Read()) { }
                return "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
            } catch(InvalidDataException){throw Error("DOCX пошкоджено.");} catch(XmlException){throw Error("DOCX містить некоректний XML.");}
        }
        throw Error("Дозволено PDF, PNG, JPEG або DOCX із відповідним вмістом.");
    }
}
