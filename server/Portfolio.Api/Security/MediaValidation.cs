using System.Buffers.Binary;
using System.Text;
namespace Portfolio.Api.Security;
public static class MediaValidation {
 public static bool IsValid(byte[] data,string mime,string filename) {
  if(data.Length is < 16 or > 5242880)return false;
  var ext=Path.GetExtension(filename).ToLowerInvariant();
  if(!(mime switch {"image/png"=>ext==".png","image/jpeg"=>ext is ".jpg" or ".jpeg","image/webp"=>ext==".webp","application/pdf"=>ext==".pdf",_=>false}))return false;
  if(mime=="image/png") {
   var offset=8;bool header=false,pixels=false,end=false;
   while(offset+12<=data.Length){var length=BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset,4));if(length>data.Length-offset-12)return false;var type=Encoding.ASCII.GetString(data,offset+4,4);var count=(int)length;
    uint crc=0xffffffff;foreach(var b in data.AsSpan(offset+4,count+4)){crc^=b;for(var bit=0;bit<8;bit++)crc=(crc&1)!=0?(crc>>1)^0xedb88320:crc>>1;}if((crc^0xffffffff)!=BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset+8+count,4)))return false;
    if(!header){if(type!="IHDR"||count!=13)return false;var w=BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset+8,4));var h=BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset+12,4));if(w==0||h==0||w>16000||h>16000||(ulong)w*h>40000000)return false;header=true;}
    if(type=="IDAT")pixels=true;offset+=12+count;if(type=="IEND"){if(count!=0)return false;end=true;break;}
   }return header&&pixels&&end&&offset==data.Length;
  }
  if(mime=="image/jpeg")return data[^2]==255&&data[^1]==217&&data.AsSpan().IndexOf(new byte[]{255,218})>=0;
  if(mime=="image/webp") {if(BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4,4))!=data.Length-8)return false;var offset=12;bool image=false;while(offset+8<=data.Length){var size=BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset+4,4));if(size>data.Length-offset-8)return false;var chunk=Encoding.ASCII.GetString(data,offset,4);if(chunk is "VP8 " or "VP8L")image=true;offset+=8+(int)size+((int)size%2);}return image&&offset==data.Length;}
  if(mime=="application/pdf"){var text=Encoding.Latin1.GetString(data);if(!text.TrimEnd().EndsWith("%%EOF",StringComparison.Ordinal)||!text.Contains("/Type")||!text.Contains("/Catalog")||!text.Contains("endobj"))return false;foreach(var marker in new[]{"/JavaScript","/JS","/Launch","/EmbeddedFile","/OpenAction","/AA","/RichMedia","/Encrypt"})if(text.Contains(marker,StringComparison.OrdinalIgnoreCase))return false;return true;}
  return false;
 }
}
