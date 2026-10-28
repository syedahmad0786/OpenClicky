import { useEffect, useRef, useState } from "react";
import { IconButton } from "../shell/ui/IconButton";
import { createBrowserBridge } from "./bridge";
import { emptyState, type BrowserState, type BrowserTransport, type Commands } from "./contracts";
import "../shell/theme.css";
import "./browser.css";
export function BrowserApp({initialState,transport:provided}:{initialState?:BrowserState;transport?:BrowserTransport}){
 const [transport]=useState(()=>provided??createBrowserBridge());
 const [state,setState]=useState(initialState??emptyState),[bridgeError,setBridgeError]=useState<string|null>(null);
 const [address,setAddress]=useState(""),[creating,setCreating]=useState(false),[workspaceName,setWorkspaceName]=useState("");
 const addressRef=useRef<HTMLInputElement>(null),newWorkspaceRef=useRef<HTMLButtonElement>(null);
 const active=state.tabs.find(t=>t.id===state.activeTabId);
 const usable=transport.available;
 function send<K extends keyof Commands>(command:K,payload:Commands[K]){if(!usable)return;try{transport.send(command,payload);}catch{setBridgeError("Browser host command failed. No action was confirmed.");}}
 useEffect(()=>{if(!usable)return;try{const off=transport.subscribe(message=>{if(message.kind==="state"){setState(message.state);setBridgeError(null);}else setBridgeError(message.message);});send("ready",{});return off;}catch{setBridgeError("Browser host unavailable. No action was confirmed.");}},[transport]);
 useEffect(()=>setAddress(active?.url??""),[active?.id,active?.url]);
 useEffect(()=>{const key=(e:KeyboardEvent)=>{if(!usable||e.defaultPrevented)return;const k=e.key.toLowerCase();if(e.ctrlKey&&!e.altKey){if(k==="l"){e.preventDefault();addressRef.current?.focus();addressRef.current?.select();}else if(k==="t"&&state.activeWorkspaceId){e.preventDefault();send("newTab",{});}else if(k==="w"&&active){e.preventDefault();send("closeTab",{tabId:active.id});}else if(k==="tab"&&state.tabs.length){e.preventDefault();const i=state.tabs.findIndex(t=>t.id===state.activeTabId);send("selectTab",{tabId:state.tabs[(i+(e.shiftKey?-1:1)+state.tabs.length)%state.tabs.length].id});}}else if(e.altKey&&!e.ctrlKey&&k==="arrowleft"&&active?.canGoBack){e.preventDefault();send("back",{});}else if(e.altKey&&!e.ctrlKey&&k==="arrowright"&&active?.canGoForward){e.preventDefault();send("forward",{});}};window.addEventListener("keydown",key);return()=>window.removeEventListener("keydown",key);},[state,transport]);
 const error=!usable?"Trusted browser host unavailable. Browser actions are disabled.":bridgeError??state.error;
 function finishWorkspace(){setCreating(false);setWorkspaceName("");newWorkspaceRef.current?.focus();}
 return <main className="browser-app">
 <header className="browser-chrome" aria-label="Browser controls">
 <div className="browser-tabs-row">
 <label className="browser-workspace"><span className="oc-sr-only">Workspace</span><select aria-label="Workspace" disabled={!usable} value={state.activeWorkspaceId??""} onChange={e=>send("selectWorkspace",{workspaceId:e.target.value})}>{!state.activeWorkspaceId&&<option value="">No workspace</option>}{state.workspaces.map(w=><option key={w.id} value={w.id}>{w.name}</option>)}</select></label>
 <IconButton ref={newWorkspaceRef} label="New workspace" icon={<span aria-hidden="true">+</span>} disabled={!usable||state.workspaces.length>=16} onClick={()=>setCreating(true)}/>
 {creating?<form className="browser-workspace-form" aria-label="Create workspace" onSubmit={e=>{e.preventDefault();if(workspaceName.trim()){send("createWorkspace",{name:workspaceName.trim()});finishWorkspace();}}}><input aria-label="Workspace name" autoFocus maxLength={80} required value={workspaceName} onChange={e=>setWorkspaceName(e.target.value)} onKeyDown={e=>{if(e.key==="Escape")finishWorkspace();}}/><button type="submit" disabled={!workspaceName.trim()}>Create</button><button type="button" onClick={finishWorkspace}>Cancel</button></form>:<div className="browser-tabs" role="tablist" aria-label="Browser tabs">{state.tabs.map(tab=><div className="browser-tab" key={tab.id}><button role="tab" aria-selected={tab.id===state.activeTabId} disabled={!usable} title={`${tab.title}\n${tab.url}`} onClick={()=>send("selectTab",{tabId:tab.id})}>{tab.isLoading?"Loading: ":""}{tab.title||"Untitled tab"}</button><IconButton label={`Close ${tab.title||"tab"}`} icon={<span aria-hidden="true">×</span>} disabled={!usable} onClick={()=>send("closeTab",{tabId:tab.id})}/></div>)}</div>}
 <IconButton label="New tab" icon={<span aria-hidden="true">+</span>} disabled={!usable||!state.activeWorkspaceId||state.tabs.length>=32} onClick={()=>send("newTab",{})}/>
 </div>
 <form className="browser-navigation" aria-label="Navigation" onSubmit={e=>{e.preventDefault();if(active&&address.trim())send("navigate",{url:address.trim()});}}>
 <IconButton label="Back" icon={<span aria-hidden="true">←</span>} disabled={!usable||!active?.canGoBack} onClick={()=>send("back",{})}/><IconButton label="Forward" icon={<span aria-hidden="true">→</span>} disabled={!usable||!active?.canGoForward} onClick={()=>send("forward",{})}/><IconButton label={active?.isLoading?"Stop":"Reload"} icon={<span aria-hidden="true">{active?.isLoading?"×":"↻"}</span>} disabled={!usable||!active} onClick={()=>send(active?.isLoading?"stop":"reload",{})}/>
 <input ref={addressRef} aria-label="Address" type="text" dir="ltr" autoComplete="off" spellCheck={false} disabled={!usable||!active} value={address} onChange={e=>setAddress(e.target.value)} onKeyDown={e=>{if(e.key==="Escape")setAddress(active?.url??"");}}/><button type="submit" disabled={!usable||!active||!address.trim()}>Go</button>
 <button type="button" disabled aria-describedby="browser-limits">Downloads</button><button type="button" disabled aria-describedby="browser-limits">Permissions</button><button type="button" disabled aria-describedby="browser-limits">Agent control</button>
 </form>
 <div className="browser-status-row"><span role={error?"alert":"status"} title={error??state.status}>{error??state.status}</span><span id="browser-limits" title="Downloads and permission prompts unavailable: no UI handlers. External protocols denied. Agent control is not exposed here. Chrome extension is separate.">Downloads unavailable · Permissions unavailable · Agent control unavailable · External protocols denied · Extension separate</span></div>
 </header>
 <section className="browser-native-space" aria-label="Native browser content area"><p>Native browser content area</p><p>Web content is displayed by the native host, not embedded in this interface.</p></section>
 </main>;
}
