using System.IO;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using OpenClicky.MeetingAudio;
namespace OpenClicky.App.Meetings;
internal static class MeetingAudioFiles
{
 internal static void Mix(IReadOnlyList<TrackResult> tracks,string output)
 {
  if(tracks.Any(t=>!t.ConfirmedStopped||t.Error!=null||t.LocalTrackPath==null)) throw new InvalidDataException("Audio track unavailable.");
  var readers=new List<AudioFileReader>();
  try {
   var sources=new List<ISampleProvider>();
   foreach(var t in tracks) { var reader=new AudioFileReader(t.LocalTrackPath!); readers.Add(reader); ISampleProvider source=reader;
    if(reader.WaveFormat.Channels==2) source=new StereoToMonoSampleProvider(source); else if(reader.WaveFormat.Channels!=1) throw new InvalidDataException("Only mono/stereo mixing is configured.");
    source=new WdlResamplingSampleProvider(source,16000); sources.Add(source);
   }
   var mix=new MixingSampleProvider(sources) {ReadFully=false}; var buffer=new float[4096]; long total=0;
   using var writer=new WaveFileWriter(output,WaveFormat.CreateIeeeFloatWaveFormat(16000,1)); int n;
   while((n=mix.Read(buffer,0,buffer.Length))>0) { total+=n; if(total>16000L*3600) throw new InvalidDataException("Mix bound exceeded."); for(int i=0;i<n;i++) buffer[i]=Math.Clamp(buffer[i]/tracks.Count,-1,1); writer.WriteSamples(buffer,0,n); }
  } finally { foreach(var r in readers) r.Dispose(); }
 }
}
