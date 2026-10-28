export type CaptureState = "idle"|"awaiting-consent"|"starting"|"recording"|"stopping"|"stopped"|"failed"|"unknown";
export type ProcessingState = "not-requested"|"queued"|"transcribing"|"extracting"|"complete"|"failed"|"cancelled";
export type Origin = "local"|"circleback"|"imported";
export interface MeetingItem {id:string;title:string;createdAt:string;origin:Origin;revision:number}
export interface MeetingDetail extends MeetingItem {segments:{id:string;startMs:number;endMs:number;text:string}[];notes:{id:string;segmentId:string;text:string;isAction:boolean}[];mediaArtifacts?:{name:string;url:string}[];mediaUrl:string|null;mediaRetained:boolean;truncated:boolean;sourceSummary:string}
export interface MeetingsState {
 items:MeetingItem[];selectedId:string|null;detail:MeetingDetail|null;
 capture:{sessionId:string|null;state:CaptureState;startedAt:string|null;sourceSummary:string;canStart:boolean;canStop:boolean;error:string|null};
 processing:{state:ProcessingState;message:string};
 sources:{revision:string;screens:{id:string;label:string}[];microphones:{id:string;label:string}[];systemAudio:{id:string;label:string}[];capabilities:{screen:boolean;microphone:boolean;systemAudio:boolean;localTranscription:boolean};unavailableReason:string|null};
 circleback:{state:"disconnected"|"configured"|"connected"|"read-failed";accountLabel:string|null;lastReadAt:string|null;canRead:boolean;message:string};status:string;error:string|null;
}
export interface Commands {
 ready:{};refresh:{};refreshSources:{};selectMeeting:{id:string};
 startRecording:{title:string;sourceRevision:string;screenId:string|null;microphoneId:string|null;systemAudioId:string|null;participantNoticeAcknowledged:true;localProcessingAcknowledged:true;retainMedia:boolean;processAfterStop:boolean;retentionDays:14};
 stopRecording:{};transcribe:{id:string};cancelProcessing:{};exportMarkdown:{id:string;revision:number};deleteMeeting:{id:string;revision:number};configureCircleback:{};readCircleback:{readConsent:true};importCircleback:{meetingId:string;readConsent:true};
}
export type Send = <K extends keyof Commands>(command:K,payload:Commands[K])=>void;
export function emptyState():MeetingsState {return {items:[],selectedId:null,detail:null,capture:{sessionId:null,state:"unknown",startedAt:null,sourceSummary:"",canStart:false,canStop:false,error:null},processing:{state:"not-requested",message:""},sources:{revision:"",screens:[],microphones:[],systemAudio:[],capabilities:{screen:false,microphone:false,systemAudio:false,localTranscription:false},unavailableReason:"Waiting for trusted host capabilities."},circleback:{state:"disconnected",accountLabel:null,lastReadAt:null,canRead:false,message:"Not connected."},status:"Waiting for trusted host.",error:null};}
