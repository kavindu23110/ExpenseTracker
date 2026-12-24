import { expect, test as setup } from "@playwright/test";
import { OWNER, OWNER_SESSION } from "./helpers";

// The test database starts empty, so the first visitor creates the owner account.
setup("create the owner account", async ({ page }) => {
  await page.goto("/");
  // The first page load compiles the app, so it gets longer.
  await expect(page.getByRole("heading", { name: "Create your account" })).toBeVisible({ timeout: 90_000 });
  await page.getByLabel("Name").fill(OWNER.name);
  await page.getByLabel("Password").fill(OWNER.password);
  await page.getByRole("button", { name: "Create account" }).click();
  await expect(page.getByRole("navigation", { name: "Main" }).first()).toBeVisible();
  await page.context().storageState({ path: OWNER_SESSION });
});
