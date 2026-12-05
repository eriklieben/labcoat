import { describe, expect, it } from "vitest";
import { attachmentLabel, attachmentUrl, isImageAttachment } from "../../src/attachments";
import { resetStore } from "../helpers/app3";

describe("attachments", () => {
  it("labels a file by its name, with the description only when it says more", () => {
    expect(attachmentLabel({ path: "/r/shot.png", description: "after login" })).toEqual({ name: "shot.png", detail: "after login" });
    expect(attachmentLabel({ path: "/r/run.log", description: "run.log" })).toEqual({ name: "run.log" });
    expect(attachmentLabel({ path: "/r/run.log", description: "/r/run.log" })).toEqual({ name: "run.log" });
    expect(attachmentLabel({ path: "C:\\r\\run.log", description: "logs\\run.log" })).toEqual({ name: "run.log" });
    expect(attachmentLabel({ path: "/r/a.txt", description: "  " })).toEqual({ name: "a.txt" });
  });

  it("previews the image types the host serves as images", () => {
    expect(["a.png", "a.JPG", "a.jpeg", "a.gif", "a.bmp", "a.webp", "a.avif"].every((p) => isImageAttachment({ path: `/r/${p}` }))).toBe(true);
    expect(isImageAttachment({ path: "/r/a.svg" })).toBe(false); // served as text: never rendered in Labcoat's origin
    expect(isImageAttachment({ path: "/r/trace.zip" })).toBe(false);
  });

  it("points at the host's endpoint, or at the mock's data in mock mode", async () => {
    await resetStore();
    expect(await attachmentUrl({ projectId: "P 1", id: "N.C.M(1)", attachments: [] }, 2)).toBe(`${location.origin}/api/tests/attachment?projectId=P+1&id=N.C.M%281%29&index=2`);
    await resetStore({}, { kind: "mock" });
    const path = "/src/demo/samples/SampleTests/TestResults/smtp-transcript.log";
    expect(await attachmentUrl({ projectId: "P1", id: "x", attachments: [{ path }] }, 0)).toMatch(/^data:text\/plain/);
    expect(await attachmentUrl({ projectId: "P1", id: "x", attachments: [] }, 0)).toBeUndefined();
  });
});
