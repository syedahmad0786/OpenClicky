using System.Text;
using System.Text.Json;
namespace OpenClicky.App.Meetings;
internal sealed class MeetingWorkspaceBridge(MeetingComposition composition, Func<string,Task<bool>> confirmDelete, Func<string,Task> saveMarkdown)
{
 internal string Nonce {get;}=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
 internal async Task<object> HandleAsync(string source,string json)
 {
  string? requestId=null;
  try {
   if(source!=MeetingWindowContracts.Entry||Encoding.UTF8.GetByteCount(json)>65536) throw new ArgumentException();
   using var doc=JsonDocument.Parse(json); var root=doc.RootElement;
   if(root.GetProperty("version").GetInt32()!=1||root.GetProperty("nonce").GetString()!=Nonce) throw new ArgumentException();
   requestId=root.GetProperty("requestId").GetString();
   if(string.IsNullOrEmpty(requestId)||requestId.Length>64||requestId.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c!='_'&&c!='-')) throw new ArgumentException();
   var payload=root.GetProperty("payload"); if(payload.ValueKind!=JsonValueKind.Object) throw new ArgumentException();
   string Id()=>payload.GetProperty("id").GetString()??throw new ArgumentException();
   switch(root.GetProperty("command").GetString()) {
    case "ready": case "refresh": break;
    case "refreshSources": composition.RefreshSources(); break;
    case "selectMeeting": composition.Select(Id()); break;
    case "startRecording": await composition.StartAsync(payload.Deserialize<MeetingStart>(MeetingWindowContracts.Json)??throw new ArgumentException()); break;
    case "stopRecording": await composition.StopAsync(); break;
    case "transcribe": composition.BeginProcessing(Id()); break;
    case "cancelProcessing": composition.CancelProcessing(); break;
    case "exportMarkdown": await saveMarkdown(composition.Export(Id(),payload.GetProperty("revision").GetInt64())); break;
    case "deleteMeeting": var id=Id(); var revision=payload.GetProperty("revision").GetInt64(); if(await confirmDelete(id)) composition.Delete(id,revision); break;
    default: return new{version=1,kind="error",requestId,code="not-configured",message="Capability is not configured."};
   }
   return new{version=1,kind="state",state=composition.State()};
  } catch { return new{version=1,kind="error",requestId,code="rejected",message="Request rejected or local operation failed. Refresh and check capture status."}; }
 }
}
