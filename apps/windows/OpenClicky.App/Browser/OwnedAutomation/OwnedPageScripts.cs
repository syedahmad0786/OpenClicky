using System.Text.Json;
using OpenClicky.Core.Browser;
namespace OpenClicky.App;
// Fixed internal scripts, never arbitrary model code. Content retains disabled host objects and web messages.
internal static class OwnedPageScripts
{
 internal static string Build(OwnedPageOperation op,JsonElement args)=>"(()=>{try{const a="+JsonSerializer.Serialize(args)+";"+(op switch {
 OwnedPageOperation.Snapshot=>"const all=[...document.querySelectorAll('a,button,input,textarea,select,[role]')].filter(e=>e.getClientRects().length);const gen=crypto.randomUUID();window.__ocSnapshot={gen,refs:new Map()};let n=0;const rows=all.slice(0,500).map(e=>{const r='e'+(++n);window.__ocSnapshot.refs.set(r,e);return r+' '+(e.getAttribute('role')||e.tagName.toLowerCase())+' '+(e.getAttribute('aria-label')||e.innerText||e.getAttribute('placeholder')||'').slice(0,200)});return JSON.stringify({url:location.href,title:document.title,snapshot:gen,text:document.body.innerText.slice(0,20000),elements:rows});",
 OwnedPageOperation.Extract=>"return document.body.innerText.slice(0,30000);",
 OwnedPageOperation.Click or OwnedPageOperation.Fill=>"const s=window.__ocSnapshot;if(!s||a.snapshot!==s.gen)return 'ERROR: latest snapshot token required';const e=s.refs.get(a.ref);if(!e||!e.isConnected)return 'ERROR: stale ref';"+(op==OwnedPageOperation.Click?"window.__ocSnapshot=null;e.focus({preventScroll:true});e.click();return 'Clicked; snapshot again';":"if(!(e instanceof HTMLInputElement||e instanceof HTMLTextAreaElement)||e.type==='file'||e.type==='password')return 'ERROR: unsupported field';window.__ocSnapshot=null;e.focus({preventScroll:true});const p=e instanceof HTMLTextAreaElement?HTMLTextAreaElement.prototype:HTMLInputElement.prototype;Object.getOwnPropertyDescriptor(p,'value').set.call(e,a.text);e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}));return 'Filled; snapshot again';"),
 OwnedPageOperation.Scroll=>"window.scrollBy(0,a.direction==='up'?-600:600);return 'Scrolled';",
 _=>"return 'ERROR: unsupported operation';"
 })+"}catch(e){return 'ERROR: page operation failed';}})()";
}
