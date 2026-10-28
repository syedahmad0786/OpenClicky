using System.Text.Json;
namespace OpenClicky.App.Meetings;
internal sealed partial class MeetingComposition
{
 internal object State()
 {
  var sources=catalog(); var items=store.List(); var detail=selected is null?null:store.Get(selected);
  return new { items=items.Select(x=>new{x.Id,x.Title,x.CreatedAt,origin=x.Origin.ToString().ToLowerInvariant(),x.Revision}), selectedId=selected,
   detail=detail is null?null:new {detail.Id,detail.Title,detail.CreatedAt,origin=detail.Origin.ToString().ToLowerInvariant(),detail.Revision,
    segments=detail.Segments.Take(200).Select(s=>new{s.Id,startMs=s.Start.TotalMilliseconds,endMs=s.End.TotalMilliseconds,s.Text}), notes=detail.Notes.Take(200),
    mediaArtifacts=MediaArtifacts(detail.Id),mediaUrl=MediaPath(detail.Id) is null?null:MeetingWindowContracts.Origin+"/media/"+detail.Id,mediaRetained=MediaPath(detail.Id)!=null,truncated=detail.Segments.Count>200||detail.Notes.Count>200,sourceSummary=detail.Consent?.Sources??"Imported"},
   capture=new{sessionId=active?.Id,state=capture,startedAt=active?.CreatedAt,sourceSummary=active?.Consent?.Sources??"",canStart=!CanStop,canStop=CanStop,error=string.IsNullOrEmpty(error)?null:error},
   processing=new{state=processing,message},sources=new{sources.Revision,screens=sources.Screens.Select(s=>new{s.Id,s.Label}),microphones=sources.Audio.Where(s=>s.Kind==OpenClicky.MeetingAudio.AudioSourceKind.Microphone).Select(s=>new{s.Id,s.Label}),systemAudio=sources.Audio.Where(s=>s.Kind==OpenClicky.MeetingAudio.AudioSourceKind.RenderLoopback).Select(s=>new{s.Id,s.Label}),capabilities=new{screen=sources.Screens.Count>0,microphone=sources.Audio.Any(s=>s.Kind==OpenClicky.MeetingAudio.AudioSourceKind.Microphone),systemAudio=sources.Audio.Any(s=>s.Kind==OpenClicky.MeetingAudio.AudioSourceKind.RenderLoopback),localTranscription=transcriber!=null},unavailableReason=(string?)null},
   circleback=new{state="disconnected",accountLabel=(string?)null,lastReadAt=(string?)null,canRead=false,message="Not configured"},status="Local library: up to 100 loaded items",error=string.IsNullOrEmpty(error)?null:error};
 }
}
