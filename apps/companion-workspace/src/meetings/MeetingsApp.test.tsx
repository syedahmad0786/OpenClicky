import { afterEach, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { MeetingsApp } from "./MeetingsApp";
import { emptyState, type MeetingsState } from "./contracts";
import { createBridge } from "./bridge";
afterEach(cleanup);
const fixture = (): MeetingsState => ({...emptyState(), capture:{sessionId:null,state:"idle",startedAt:null,sourceSummary:"",canStart:true,canStop:false,error:null},sources:{revision:"r1",screens:[],microphones:[{id:"mic",label:"Microphone one"}],systemAudio:[],capabilities:{screen:false,microphone:true,systemAudio:false,localTranscription:true},unavailableReason:"Screen unavailable"}});
it("fails closed without trusted host and rejects wrong kind/version",()=>{
 expect(createBridge({})).toBeNull();
 expect(createBridge({__OPENCLICKY_WINDOW__:{version:2,kind:"meetings",nonce:"n"}})).toBeNull();
 render(<MeetingsApp/>); expect(screen.getByRole("button",{name:"Start recording"})).toBeDisabled();
});
it("requires source-bound unchecked consent and dispatches exact receipt",()=>{
 const send=vi.fn(); const state=fixture(); const view=render(<MeetingsApp fixture={{state,send}}/>);
 const start=screen.getByRole("button",{name:"Start recording"}); expect(start).toBeDisabled();
 fireEvent.change(screen.getByLabelText("Microphone"),{target:{value:"mic"}});
 fireEvent.click(screen.getByLabelText(/I have notified/)); fireEvent.click(screen.getByLabelText(/I acknowledge local/));
 expect(start).toBeEnabled(); fireEvent.click(start);
 expect(send).toHaveBeenCalledWith("startRecording",expect.objectContaining({sourceRevision:"r1",microphoneId:"mic",participantNoticeAcknowledged:true,localProcessingAcknowledged:true,retentionDays:14}));
 view.rerender(<MeetingsApp fixture={{state:{...state,sources:{...state.sources,revision:"r2"}},send}}/>);
 expect(screen.getByLabelText(/I have notified/)).not.toBeChecked(); expect(start).toBeDisabled();
});
it("unknown capture blocks Start and Stop survives processing failure",()=>{
 const state=fixture(); state.capture.state="unknown"; state.processing.state="failed";
 const send=vi.fn(); render(<MeetingsApp fixture={{state,send}}/>);
 expect(screen.getByText(/Capture may still be running/)).toBeInTheDocument();
 expect(screen.getByRole("button",{name:"Start recording"})).toBeDisabled();
 fireEvent.click(screen.getByRole("button",{name:"Stop recording"})); expect(send).toHaveBeenCalledWith("stopRecording",{});
});
it("renders empty states and explicit synthetic label",()=>{
 render(<MeetingsApp fixture={{state:fixture(),send:vi.fn()}}/>);
 expect(screen.getByText("Synthetic preview")).toBeInTheDocument(); expect(screen.getByText("No meetings loaded.")).toBeInTheDocument();
});
it("links extracts to source windows and dispatches native export/delete revisions",async()=>{
 const state=fixture();state.detail={id:"d",title:"Fixture meeting",createdAt:"2026-10-28",origin:"imported",revision:7,segments:[{id:"s",startMs:30000,endMs:60000,text:"Source text only"}],notes:[{id:"n",segmentId:"s",text:"Source text only",isAction:false}],mediaRetained:false,mediaUrl:null,truncated:true,sourceSummary:"Imported"};
 const send=vi.fn();render(<MeetingsApp fixture={{state,send}}/>);
 expect(screen.getByText("Audio segment 00:30–01:00")).toBeInTheDocument();
 fireEvent.click(screen.getByRole("button",{name:"Extractive notes"}));fireEvent.click(screen.getByRole("button",{name:"View source segment"}));
 await new Promise(resolve=>setTimeout(resolve,10)); expect(document.activeElement?.id).toBe("segment-s");
 fireEvent.click(screen.getByRole("button",{name:"Export Markdown…"}));fireEvent.click(screen.getByRole("button",{name:"Delete meeting…"}));
 expect(send).toHaveBeenCalledWith("exportMarkdown",{id:"d",revision:7});expect(send).toHaveBeenCalledWith("deleteMeeting",{id:"d",revision:7});expect(screen.getByText("Fixture meeting")).toBeInTheDocument();
});
it("source and retention edits reset consent; provider read is separate",()=>{
 const send=vi.fn();render(<MeetingsApp fixture={{state:fixture(),send}}/>);
 fireEvent.click(screen.getByLabelText(/I have notified/));fireEvent.click(screen.getByLabelText(/I acknowledge local/));
 fireEvent.click(screen.getByLabelText("Retain media for 14 days"));expect(screen.getByLabelText(/I have notified/)).not.toBeChecked();
 expect(screen.getByRole("button",{name:"Read Circleback"})).toBeDisabled();
 fireEvent.click(screen.getByRole("button",{name:"Configure Circleback…"}));expect(send).toHaveBeenCalledWith("configureCircleback",{});expect(send).not.toHaveBeenCalledWith("readCircleback",expect.anything());
});
it("Stop bypasses transcribing and cancel does not change capture",()=>{
 const state=fixture();state.capture.state="recording";state.processing.state="transcribing";
 const send=vi.fn();render(<MeetingsApp fixture={{state,send}}/>);fireEvent.click(screen.getByRole("button",{name:"Cancel processing"}));fireEvent.click(screen.getByRole("button",{name:"Stop recording"}));
 expect(send.mock.calls).toEqual([["cancelProcessing",{}],["stopRecording",{}]]);expect(screen.getByText("Capture: recording")).toBeInTheDocument();
});
it("exposes host errors and empty transcript/notes honestly",()=>{
 const state=fixture();state.error="Native fixture error";state.detail={id:"d",title:"Empty",createdAt:"2026-10-28",origin:"local",revision:1,segments:[],notes:[],mediaUrl:null,mediaRetained:false,truncated:false,sourceSummary:"Microphone"};
 render(<MeetingsApp fixture={{state,send:vi.fn()}}/>);expect(screen.getByRole("alert")).toHaveTextContent("Native fixture error");expect(screen.getByText("No transcript segments available.")).toBeInTheDocument();
 fireEvent.click(screen.getByRole("button",{name:"Extractive notes"}));expect(screen.getByText("No supported notes were found.")).toBeInTheDocument();
});
it("returns keyboard focus between library and detail",async()=>{
 render(<MeetingsApp fixture={{state:fixture(),send:vi.fn()}}/>);fireEvent.click(screen.getByRole("button",{name:"New recording"}));await new Promise<void>(resolve=>queueMicrotask(resolve));expect(screen.getByRole("heading",{name:"Prepare a recording"})).toHaveFocus();
 fireEvent.click(screen.getByRole("button",{name:"Back to library"}));await new Promise<void>(resolve=>queueMicrotask(resolve));expect(screen.getByRole("heading",{name:"Library"})).toHaveFocus();
});

it("keeps Stop available while Start awaits host confirmation",()=>{
 const send=vi.fn();render(<MeetingsApp fixture={{state:fixture(),send}}/>);
 fireEvent.change(screen.getByLabelText("Microphone"),{target:{value:"mic"}});fireEvent.click(screen.getByLabelText(/I have notified/));fireEvent.click(screen.getByLabelText(/I acknowledge local/));fireEvent.click(screen.getByRole("button",{name:"Start recording"}));
 expect(screen.getByRole("button",{name:"Start recording"})).toBeDisabled();fireEvent.click(screen.getByRole("button",{name:"Stop recording"}));expect(send).toHaveBeenLastCalledWith("stopRecording",{});
});
