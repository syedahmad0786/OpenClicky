import { expect, it, vi } from "vitest";
import { createBridge, retainedMediaUrl } from "./bridge";
import { emptyState } from "./contracts";
it("binds commands to bootstrap nonce, sends ready once and unsubscribes",()=>{
 const postMessage=vi.fn(), addEventListener=vi.fn(),removeEventListener=vi.fn();
 const host={__OPENCLICKY_WINDOW__:{version:1,kind:"meetings",nonce:"fixture-nonce"},chrome:{webview:{postMessage,addEventListener,removeEventListener}}};
 const bridge=createBridge(host)!; const state=vi.fn(),error=vi.fn(); const off=bridge.subscribe(state,error); bridge.ready();bridge.ready();
 expect(postMessage.mock.calls.map(c=>c[0].command)).toEqual(["ready","refresh"]);
 expect(postMessage.mock.calls[0][0]).toEqual({version:1,nonce:"fixture-nonce",requestId:"m_1",command:"ready",payload:{}});
 addEventListener.mock.calls[0][1]({data:{version:1,kind:"state",state:emptyState()}});expect(state).toHaveBeenCalled();
 addEventListener.mock.calls[0][1]({data:{version:2,kind:"state",state:emptyState()}});expect(error).toHaveBeenCalled();
 host.__OPENCLICKY_WINDOW__.nonce="changed"; expect(()=>bridge.send("stopRecording",{})).toThrow();off();expect(removeEventListener).toHaveBeenCalled();
});
it("refuses browser bootstrap and arbitrary or unretained media",()=>{
 expect(createBridge({__OPENCLICKY_WINDOW__:{version:1,kind:"browser",nonce:"n"}})).toBeNull();
 for(const url of ["file:///secret.wav","https://provider.example/private","javascript:alert(1)","/relative"]){expect(retainedMediaUrl(url,true)).toBeNull();}
 expect(retainedMediaUrl("https://openclicky-meetings-ui.local/media/test",false)).toBeNull();
 expect(retainedMediaUrl("https://openclicky-meetings-ui.local/media/test",true)).toBeTruthy();
});
