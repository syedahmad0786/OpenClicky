using OpenClicky.Recording;
using OpenClicky.MeetingAudio;
namespace OpenClicky.App.Meetings;
internal sealed record MeetingScreen(string Id, string Label, ScreenRectangle Rectangle);
internal sealed record MeetingSources(string Revision, IReadOnlyList<MeetingScreen> Screens, IReadOnlyList<AudioSourceDescriptor> Audio);
internal sealed record MeetingStart(string Title, string SourceRevision, string? ScreenId, string? MicrophoneId, string? SystemAudioId, bool ParticipantNoticeAcknowledged, bool LocalProcessingAcknowledged, bool RetainMedia, bool ProcessAfterStop, int RetentionDays);
internal static class MeetingWindowContracts
{
 internal const string Origin = "https://openclicky-meetings-ui.local";
 internal const string Entry = Origin + "/meetings.html";
 internal static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web);
}
