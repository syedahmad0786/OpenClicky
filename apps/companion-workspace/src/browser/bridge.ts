import { z } from "zod";
import { browserStateSchema, type BrowserTransport, type BrowserMessage } from "./contracts";
// Local shape deliberately matches the common bridge, without a global Window declaration.
type Bootstrap = {version:1;kind:"browser"|"meetings";nonce:string};
type HostWindow = {__OPENCLICKY_WINDOW__?:unknown;chrome?:{webview?:{postMessage(value:unknown):void;addEventListener(type:"message",listener:(event:MessageEvent)=>void):void;removeEventListener(type:"message",listener:(event:MessageEvent)=>void):void}}};
const incoming=z.discriminatedUnion("kind",[z.object({version:z.literal(1),kind:z.literal("state"),state:browserStateSchema}),z.object({version:z.literal(1),kind:z.literal("error"),requestId:z.string().regex(/^[A-Za-z0-9_-]{1,64}$/),code:z.string(),message:z.string()})]);
export function createBrowserBridge(host:HostWindow=window as unknown as HostWindow):BrowserTransport {
 const bootstrap=host.__OPENCLICKY_WINDOW__ as Bootstrap|undefined;
 const webview=host.chrome?.webview;
 const available=!!(bootstrap?.version===1&&bootstrap.kind==="browser"&&typeof bootstrap.nonce==="string"&&bootstrap.nonce.length&&webview&&typeof webview.postMessage==="function"&&typeof webview.addEventListener==="function"&&typeof webview.removeEventListener==="function");
 let count=0,ready=false;
 return {available,send(command,payload){if(!available||!webview||!bootstrap||(command==="ready"&&ready))return; const envelope={version:1,nonce:bootstrap.nonce,requestId:`browser_${++count}`,command,payload};if(new TextEncoder().encode(JSON.stringify(envelope)).length>65536)return;webview.postMessage(envelope);if(command==="ready")ready=true;},subscribe(listener){if(!available||!webview)return()=>{};const receive=(event:MessageEvent)=>{const parsed=incoming.safeParse(event.data);if(parsed.success)listener(parsed.data as BrowserMessage);};webview.addEventListener("message",receive);return()=>webview.removeEventListener("message",receive);}};
}
