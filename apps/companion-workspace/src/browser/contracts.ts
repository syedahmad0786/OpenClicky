import { z } from "zod";
export const browserStateSchema = z.object({
 workspaces:z.array(z.object({id:z.string(),name:z.string()})).max(16),activeWorkspaceId:z.string().nullable(),
 tabs:z.array(z.object({id:z.string(),title:z.string(),url:z.string(),isLoading:z.boolean(),canGoBack:z.boolean(),canGoForward:z.boolean()})).max(32),activeTabId:z.string().nullable(),status:z.string(),error:z.string().nullable(),
 capabilities:z.object({downloads:z.boolean(),permissions:z.boolean(),agentControl:z.boolean()})
});
export type BrowserState = z.infer<typeof browserStateSchema>;
export type Commands = {ready:{};createWorkspace:{name:string};selectWorkspace:{workspaceId:string};newTab:{url?:string};selectTab:{tabId:string};closeTab:{tabId:string};navigate:{url:string};back:{};forward:{};reload:{};stop:{}};
export type BrowserMessage = {version:1;kind:"state";state:BrowserState}|{version:1;kind:"error";requestId:string;code:string;message:string};
export interface BrowserTransport { available:boolean;send<K extends keyof Commands>(command:K,payload:Commands[K]):void;subscribe(listener:(message:BrowserMessage)=>void):()=>void }
export const emptyState:BrowserState={workspaces:[],activeWorkspaceId:null,tabs:[],activeTabId:null,status:"Waiting for native browser state",error:null,capabilities:{downloads:false,permissions:false,agentControl:false}};
