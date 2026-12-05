/**
 * Files a test attached to its result (docs/contract.md "Test attachments"): MSTest's TestContext.AddResultFile, or
 * any framework that reports a FileArtifactProperty.
 *
 *   GET /api/tests/attachment?projectId&id&index   → the file: raster images and text inline, everything else a download
 *
 * With ?mock the files come from mock/attachments.ts (data: URLs).
 */
import type { TestAttachment, TestNode } from "./contract";
import { getStore } from "./store";
import { fileName } from "./util";

const IMAGE = /\.(png|jpe?g|gif|bmp|webp|avif)$/i;

/** The attachment is shown as a picture (the host serves these extensions as images). */
export const isImageAttachment = (a: TestAttachment) => IMAGE.test(a.path);

/** What a row shows: the file name, plus the framework's description when it says more than the name. */
export function attachmentLabel(a: TestAttachment): { name: string; detail?: string } {
  const name = fileName(a.path);
  const d = a.description?.trim();
  return d && d !== name && d !== a.path && fileName(d) !== name ? { name, detail: d } : { name };
}

/** URL of the `index`th attachment of the test's current result (mock: a data: URL). */
export async function attachmentUrl(t: Pick<TestNode, "projectId" | "id" | "attachments">, index: number): Promise<string | undefined> {
  if (getStore().get().transport === "mock") return (await import("./mock/attachments")).mockAttachmentUrl(t.attachments?.[index]?.path);
  const q = new URLSearchParams({ projectId: t.projectId, id: t.id, index: String(index) });
  return new URL(`./api/tests/attachment?${q}`, location.href).href;
}
