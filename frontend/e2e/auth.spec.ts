import { expect, test } from "@playwright/test";
import { OWNER } from "./helpers";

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
