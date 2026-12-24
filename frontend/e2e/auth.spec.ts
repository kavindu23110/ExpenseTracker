import { expect, test, type Page } from "@playwright/test";
import { OWNER, openTab } from "./helpers";
import { startMailServer } from "./mail";

test.describe("signing in", () => {
  test.use({ storageState: { cookies: [], origins: [] } });

  test("a wrong password is refused", async ({ page }) => {
    await page.goto("/");
    await page.getByLabel("Name").fill(OWNER.name);
    await page.getByLabel("Password").fill("not-the-password");
    await page.getByRole("button", { name: "Sign in" }).click();
    await expect(page.getByRole("alert")).toBeVisible();
    await expect(page.getByRole("navigation", { name: "Main" })).toHaveCount(0);
  });

  test("the owner can sign in", async ({ page }) => {
    await page.goto("/");
    await page.getByLabel("Name").fill(OWNER.name);
    await page.getByLabel("Password").fill(OWNER.password);
    await page.getByRole("button", { name: "Sign in" }).click();
    await expect(page.getByRole("navigation", { name: "Main" }).first()).toBeVisible();
  });

  for (const phone of [false, true]) {
    test(`a member can sign out from the ${phone ? "phone" : "desktop"} menu`, async ({ page }) => {
      if (phone) await page.setViewportSize({ width: 390, height: 844 });
      await page.goto("/");
      await page.getByLabel("Name").fill(OWNER.name);
      await page.getByLabel("Password").fill(OWNER.password);
      await page.getByRole("button", { name: "Sign in" }).click();
      const menu = page.getByRole("navigation", { name: "Main" });
      if (phone) await menu.getByRole("button", { name: "More" }).click();
      await expect(menu.getByRole("button", { name: "Sign out" })).toBeVisible();
      await menu.getByRole("button", { name: "Sign out" }).click();
      await expect(page.getByRole("heading", { name: "Sign in" })).toBeVisible();

      await page.reload();
      await expect(page.getByRole("heading", { name: "Sign in" })).toBeVisible();
      expect((await page.request.get("/api/dashboard")).status()).toBe(401);
    });
  }
});

const NOBODY = { storageState: { cookies: [], origins: [] } };

test("someone who registers can sign in only after the owner approves", async ({ page, browser }) => {
  const visitor = await (await browser.newContext(NOBODY)).newPage();
  await visitor.goto("/");
  await visitor.getByRole("button", { name: "Register", exact: true }).click();
  await visitor.getByLabel("Organization").fill("Home");
  await visitor.getByLabel("Name").fill("Newcomer");
  await visitor.getByLabel("Password", { exact: true }).fill("newcomer-pass");
  await visitor.getByLabel("Repeat password").fill("something-else");
  await visitor.getByRole("button", { name: "Register", exact: true }).click();
  await expect(visitor.getByRole("alert").filter({ hasText: "not the same" })).toBeVisible();
  await visitor.getByLabel("Repeat password").fill("newcomer-pass");
  await visitor.getByLabel("Organization").fill("No such place");
  await expect(visitor.getByText("There is no organization with that name.")).toBeVisible();
  await expect(visitor.getByRole("button", { name: "Register", exact: true })).toBeDisabled();
  await visitor.getByLabel("Organization").fill("home");
  await visitor.getByRole("button", { name: "Register", exact: true }).click();
  await expect(visitor.getByRole("heading", { name: "Request sent" })).toBeVisible();

  await visitor.getByRole("button", { name: "Back to sign in" }).click();
  await visitor.getByLabel("Password").fill("newcomer-pass");
  await visitor.getByRole("button", { name: "Sign in" }).click();
  await expect(visitor.getByText("The owner has not approved your account yet.")).toBeVisible();
  expect((await visitor.request.get("/api/dashboard")).status()).toBe(401);
  expect((await visitor.request.get("/api/auth/requests")).status()).toBe(401);

  await page.goto("/");
  await expect(page.getByLabel("1 waiting to join").first()).toBeVisible();
  await page.goto("/#members");
  await page.getByRole("button", { name: "Approve Newcomer" }).click();
  await expect(page.getByRole("button", { name: "Approve Newcomer" })).toHaveCount(0);

  await visitor.getByRole("button", { name: "Sign in" }).click();
  await expect(visitor.getByRole("navigation", { name: "Main" }).first()).toBeVisible();
  expect((await visitor.request.get("/api/auth/invites")).status()).toBe(403);
  expect((await visitor.request.get("/api/settings/email")).status()).toBe(403);
  await visitor.context().close();

  await removeMember(page, "Newcomer");
});

test("the owner emails an invitation that works once", async ({ page, browser }) => {
  const mail = await startMailServer();
  try {
    await page.goto("/#members");
    await page.getByRole("button", { name: "Set up email" }).click();
    await page.getByRole("region", { name: "Email account" }).getByLabel("Email address").fill("home@example.com");
    await page.getByLabel("Email password").fill("mail-password");
    await page.getByLabel("Mail server").fill("localhost");
    await page.getByLabel("Port").fill(String(mail.port));
    await expect(page.getByLabel("Site address")).toHaveValue(new URL(page.url()).origin);
    await page.getByRole("button", { name: "Save email account" }).click();
    await page.getByRole("button", { name: "Send test email" }).click();
    await expect(page.getByText("Test email sent to home@example.com.")).toBeVisible();
    expect(await (await page.request.get("/api/settings/email")).text()).not.toContain("mail-password");

    await openTab(page, "Members");
    // Settings has an "Email address" too, and may still be showing.
    await page.getByRole("region", { name: "Joining" }).getByLabel("Email address").fill("guest@example.com");
    await page.getByRole("button", { name: "Send invitation" }).click();
    await expect(page.getByText("Invitation sent to guest@example.com.")).toBeVisible();
    const { to, text } = mail.messages.at(-1)!;
    expect(to).toBe("guest@example.com");
    const link = text.match(/http:\/\/\S+#join=1\.[0-9a-f]{64}/)![0];

    const guest = await (await browser.newContext(NOBODY)).newPage();
    await guest.goto(link);
    await expect(guest.getByRole("heading", { name: "You're invited" })).toBeVisible();
    await guest.getByLabel("Name").fill("Invited Guest");
    await guest.getByLabel("Password", { exact: true }).fill("guest-password");
    await guest.getByLabel("Repeat password").fill("guest-password");
    await guest.getByRole("button", { name: "Create account" }).click();
    await expect(guest.getByRole("navigation", { name: "Main" }).first()).toBeVisible();
    expect(guest.url()).not.toContain("join=");
    expect((await (await guest.request.get("/api/auth/session")).json()).email).toBe("guest@example.com");
    await guest.context().close();

    const token = link.split("#join=")[1];
    const again = await page.request.post("/api/auth/invites/accept", { data: { token, name: "Second Guest", password: "guest-password" } });
    expect(again.status()).toBe(422);

    await page.reload();
    await expect(page.getByRole("button", { name: "Cancel invitation to guest@example.com" })).toHaveCount(0);
    await removeMember(page, "Invited Guest");
  } finally {
    await page.request.delete("/api/settings/email");
    mail.close();
  }
});

/** Takes a member out again, so the other tests see the household they expect. */
async function removeMember(page: Page, name: string) {
  const members: { id: number; name: string }[] = await (await page.request.get("/api/auth/members")).json();
  const member = members.find((m) => m.name === name);
  expect(member).toBeDefined();
  expect((await page.request.delete(`/api/auth/members/${member!.id}`)).status()).toBe(204);
}
