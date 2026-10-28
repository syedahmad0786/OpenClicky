import { readFileSync } from "node:fs";
import { expect, it } from "vitest";
it("reuses dark/light/system theme tokens and honors reduced motion and focus",()=>{
 const css=readFileSync("src/meetings/meetings.css","utf8");
 const app=readFileSync("src/meetings/MeetingsApp.tsx","utf8");
 expect(app).toContain('../shell/theme.css');expect(css).toContain("var(--panel)");expect(css).toContain(":focus-visible");expect(css).toContain("prefers-reduced-motion:reduce");expect(css).toContain("min-height:44px");
});

