import { afterEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { BrowserApp } from "./BrowserApp";
import { createBrowserBridge } from "./bridge";
import type { BrowserState, BrowserTransport } from "./contracts";
afterEach(cleanup);
const fixture: BrowserState = { workspaces: [{id:"w",name:"Work"}], activeWorkspaceId:"w", tabs:[{id:"t",title:"<img src=x onerror=alert(1)>",url:"https://example.test/",isLoading:false,canGoBack:true,canGoForward:false}],activeTabId:"t",status:"Native status",error:null,capabilities:{downloads:false,permissions:false,agentControl:false}};
function fake(){return {available:true,send:vi.fn(),subscribe:vi.fn(()=>()=>{})} satisfies BrowserTransport;}
describe("browser chrome",()=>{
 it("fails closed without host and never creates a fixture",()=>{render(<BrowserApp/>);expect(screen.getByRole("alert")).toHaveTextContent("Trusted browser host unavailable");expect(screen.getByRole("button",{name:"New tab"})).toBeDisabled();});
 it("sends only ready on mount, renders source as text and no iframe",()=>{const transport=fake();const {container}=render(<BrowserApp initialState={fixture} transport={transport}/>);expect(transport.send.mock.calls).toEqual([["ready",{}]]);expect(screen.getByRole("tab")).toHaveTextContent(fixture.tabs[0].title);expect(container.querySelector("img,iframe")).toBeNull();expect(screen.getByLabelText("Address")).toHaveValue(fixture.tabs[0].url);expect(screen.getByText(/Downloads unavailable/)).toBeInTheDocument();});
 it("navigates without fabricating loading and honors native history",()=>{const transport=fake();render(<BrowserApp initialState={fixture} transport={transport}/>);fireEvent.change(screen.getByLabelText("Address"),{target:{value:"https://next.test"}});fireEvent.submit(screen.getByLabelText("Navigation"));expect(transport.send).toHaveBeenLastCalledWith("navigate",{url:"https://next.test"});expect(screen.getByRole("button",{name:"Reload"})).toBeEnabled();expect(screen.getByRole("button",{name:"Forward"})).toBeDisabled();});
 it("focuses address, cycles tabs, closes tabs and stops real loading",()=>{const transport=fake();render(<BrowserApp transport={transport} initialState={{...fixture,tabs:[{...fixture.tabs[0],isLoading:true},{...fixture.tabs[0],id:"t2"}]}}/>);fireEvent.keyDown(window,{key:"l",ctrlKey:true});expect(screen.getByLabelText("Address")).toHaveFocus();fireEvent.keyDown(window,{key:"Tab",ctrlKey:true});expect(transport.send).toHaveBeenLastCalledWith("selectTab",{tabId:"t2"});fireEvent.keyDown(window,{key:"w",ctrlKey:true});expect(transport.send).toHaveBeenLastCalledWith("closeTab",{tabId:"t"});fireEvent.click(screen.getByRole("button",{name:"Stop"}));expect(transport.send).toHaveBeenLastCalledWith("stop",{});});
 it("creates and selects workspaces only on explicit action",()=>{const transport=fake();render(<BrowserApp transport={transport} initialState={fixture}/>);fireEvent.click(screen.getByRole("button",{name:"New workspace"}));fireEvent.change(screen.getByLabelText("Workspace name"),{target:{value:"Personal"}});fireEvent.submit(screen.getByLabelText("Create workspace"));expect(transport.send).toHaveBeenLastCalledWith("createWorkspace",{name:"Personal"});fireEvent.change(screen.getByLabelText("Workspace"),{target:{value:"w"}});expect(transport.send).toHaveBeenLastCalledWith("selectWorkspace",{workspaceId:"w"});});
});
describe("trusted bridge",()=>{
 it.each([undefined,{version:2,kind:"browser",nonce:"n"},{version:1,kind:"meetings",nonce:"n"},{version:1,kind:"browser",nonce:""}])("rejects invalid bootstrap %j",bootstrap=>{const postMessage=vi.fn();const bridge=createBrowserBridge({__OPENCLICKY_WINDOW__:bootstrap,chrome:{webview:{postMessage,addEventListener:vi.fn(),removeEventListener:vi.fn()}}});expect(bridge.available).toBe(false);bridge.send("ready",{});expect(postMessage).not.toHaveBeenCalled();});
 it("uses exact envelopes, sends ready once, validates incoming states, removes listener",()=>{const postMessage=vi.fn(),addEventListener=vi.fn(),removeEventListener=vi.fn();const bridge=createBrowserBridge({__OPENCLICKY_WINDOW__:{version:1,kind:"browser",nonce:"synthetic"},chrome:{webview:{postMessage,addEventListener,removeEventListener}}});bridge.send("ready",{});bridge.send("ready",{});expect(postMessage).toHaveBeenCalledTimes(1);expect(postMessage.mock.calls[0][0]).toEqual({version:1,nonce:"synthetic",requestId:expect.stringMatching(/^[A-Za-z0-9_-]{1,64}$/),command:"ready",payload:{}});const listener=vi.fn();const dispose=bridge.subscribe(listener);const receive=addEventListener.mock.calls[0][1];receive({data:{version:2,kind:"state",state:fixture}});receive({data:{version:1,kind:"state",state:{...fixture,tabs:"bad"}}});expect(listener).not.toHaveBeenCalled();receive({data:{version:1,kind:"state",state:fixture}});expect(listener).toHaveBeenCalledTimes(1);dispose();expect(removeEventListener).toHaveBeenCalledWith("message",receive);});
});

it("accepts host state and error updates without automatic mutations and unsubscribes",()=>{
 let receive:((message:import("./contracts").BrowserMessage)=>void)|undefined;
 const off=vi.fn(),transport:BrowserTransport={available:true,send:vi.fn(),subscribe:listener=>{receive=listener;return off;}};
 const view=render(<BrowserApp transport={transport}/>);
 expect(screen.getByRole("button",{name:"New tab"})).toBeDisabled();
 act(()=>receive?.({version:1,kind:"state",state:fixture}));
 expect(screen.getByLabelText("Address")).toHaveValue(fixture.tabs[0].url);
 act(()=>receive?.({version:1,kind:"error",requestId:"r",code:"denied",message:"Navigation denied"}));
 expect(screen.getByRole("alert")).toHaveTextContent("Navigation denied");
 expect(transport.send).toHaveBeenCalledTimes(1);view.unmount();expect(off).toHaveBeenCalledTimes(1);
});
it("supports new-tab and history shortcuts, ignores ordinary typing",()=>{
 const transport=fake();render(<BrowserApp transport={transport} initialState={fixture}/>);
 fireEvent.keyDown(window,{key:"t",ctrlKey:true});expect(transport.send).toHaveBeenLastCalledWith("newTab",{});
 fireEvent.keyDown(window,{key:"ArrowLeft",altKey:true});expect(transport.send).toHaveBeenLastCalledWith("back",{});
 const count=transport.send.mock.calls.length;fireEvent.keyDown(window,{key:"t"});expect(transport.send).toHaveBeenCalledTimes(count);
});
it("does not expose missing-host fixture actions even if fixture state is supplied",()=>{
 const transport={...fake(),available:false};render(<BrowserApp transport={transport} initialState={fixture}/>);
 fireEvent.keyDown(window,{key:"t",ctrlKey:true});expect(transport.send).not.toHaveBeenCalled();expect(screen.getByLabelText("Address")).toBeDisabled();
});
