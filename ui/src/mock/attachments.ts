// ATTACHMENT mock: the files the mock's failing tests attach (see mockServer.ts), as data: URLs for
// attachmentUrl (../attachments.ts).
import type { TestAttachment } from "../contract";

const ROOT = "/src/demo/samples";
const screenshot = `<svg xmlns="http://www.w3.org/2000/svg" width="320" height="180" viewBox="0 0 320 180"><rect width="320" height="180" fill="#f3f3f3"/><rect x="16" y="16" width="288" height="24" rx="4" fill="#d0d0d0"/><text x="160" y="104" font-family="sans-serif" font-size="14" text-anchor="middle" fill="#a4262c">Loading forecast…</text></svg>`;

const FILES: Record<string, string> = {
  [`${ROOT}/AspireSample.Tests/TestResults/weather-page.png`]: `data:image/svg+xml;charset=utf-8,${encodeURIComponent(screenshot)}`,
  [`${ROOT}/AspireSample.Tests/TestResults/browser-console.log`]: `data:text/plain;charset=utf-8,${encodeURIComponent("[warn] GET /api/weatherforecast pending for 30000 ms\n[error] Timed out waiting for table#forecast\n")}`,
  [`${ROOT}/SampleTests/TestResults/smtp-transcript.log`]: `data:text/plain;charset=utf-8,${encodeURIComponent("220 smtp.contoso.local ESMTP\nEHLO tests\nMAIL FROM:<shop@contoso.com>\n451 4.3.0 Temporary failure, try again later\n")}`,
};

/** The attachments of the mock tests, by test method. */
export const MOCK_ATTACHMENTS: Record<string, TestAttachment[]> = {
  WeatherPage_RendersForecastTable: [
    { path: `${ROOT}/AspireSample.Tests/TestResults/weather-page.png`, name: "Screenshot", description: "The page when the test timed out" },
    { path: `${ROOT}/AspireSample.Tests/TestResults/browser-console.log` },
  ],
  PlaceOrder_SendsConfirmationEmail: [{ path: `${ROOT}/SampleTests/TestResults/smtp-transcript.log`, name: "Result file", description: "smtp-transcript.log" }],
};

export function mockAttachmentUrl(path: string | undefined): string | undefined {
  return path ? FILES[path] : undefined;
}
