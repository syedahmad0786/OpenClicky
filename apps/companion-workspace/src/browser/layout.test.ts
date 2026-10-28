import { readFileSync } from "node:fs";
const css=readFileSync("src/browser/browser.css","utf8");
import app from "./BrowserApp.tsx?raw";
import entry from "./main.tsx?raw";
import { describe, expect, it } from "vitest";
describe("browser layout trust boundaries",()=>{


 it("preserves the exact 44+44+32 native chrome inset",()=>{expect(css).toContain("height:120px;min-height:120px");expect(css).toContain("height:44px");expect(css).toContain("height:32px");expect(css).toContain("overflow-x:auto");});
 it("uses shared light/dark/custom accent tokens and reduced motion",()=>{expect(app).toContain('../shell/theme.css');expect(css).toContain("var(--accent-text)");expect(css).toContain("var(--panel)");expect(css).toContain("prefers-reduced-motion:reduce");expect(css).toContain("data-reduced-motion=true");expect(css).not.toMatch(/#[0-9a-f]{3,8}\b/i);});
 it("never embeds web content or installs an automatic preview",()=>{expect(app).not.toMatch(/dangerouslySetInnerHTML|<iframe/);expect(entry).not.toContain("preview");});
});
