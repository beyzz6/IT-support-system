import { expect, test } from "@playwright/test";
import { Buffer } from "node:buffer";

const password = "isolated-test-password";
const baseURL = "http://localhost:5193";

async function login(page, role) {
  await page.goto("/login");
  await page.getByLabel("Email Address", { exact: true }).fill(role + "@example.invalid");
  await page.getByLabel("Password", { exact: true }).fill(password);
  await page.getByRole("button", { name: "Sign In", exact: true }).click();
  await expect(page).toHaveURL(/\/dashboard$/);
}

test("employee creates and uploads, technician comments and resolves, admin receives notification", async ({ browser }) => {
  const employee = await browser.newPage({ baseURL });
  const technician = await browser.newPage({ baseURL });
  const admin = await browser.newPage({ baseURL });
  try {
    await login(admin, "admin");
    await login(employee, "employee");
    await login(technician, "tech");
    await employee.goto("/create-incident");
    const title = `Playwright incident ${Date.now()}`;
    await employee.getByLabel(/Incident Summary/).fill(title);
    await employee.getByLabel(/Detailed Description/).fill("Isolated automatic browser test.");
    await employee.locator('input[type="file"]').setInputFiles({
      name: "browser-fixture.txt", mimeType: "text/plain", buffer: Buffer.from("Isolated file"),
    });
    const upload = employee.waitForResponse(response => response.ok() && response.request().method() === "POST" &&
      response.url().endsWith("/attachments"));
    await employee.locator('form button[type="submit"]').click();
    await upload;
    await admin.getByRole("button", { name: /Notifications, .* unread/ }).click();
    await expect(admin.locator("#notification-dropdown").getByText("New incident", { exact: true }).first()).toBeVisible();

    await admin.goto("/incidents");
    await admin.getByLabel("Search incidents", { exact: true }).fill(title);
    await admin.getByRole("row").filter({ hasText: title }).getByRole("button", { name: "View", exact: true }).click();
    const details = admin.getByRole("dialog", { name: title });
    await details.locator("select").filter({ has: admin.locator("option", { hasText: "Isolated tech" }) })
      .selectOption({ label: "Isolated tech (tech@example.invalid)" });
    const assigned = admin.waitForResponse(response => response.ok() && response.url().endsWith("/assign"));
    await details.getByRole("button", { name: "Assign", exact: true }).click();
    await assigned;

    await technician.goto("/incidents");
    await technician.getByRole("row").filter({ hasText: title }).getByRole("button", { name: "View", exact: true }).click();
    const technicianDetails = technician.getByRole("dialog", { name: title });
    await technicianDetails.getByRole("button", { name: /Comments/ }).click();
    await technicianDetails.locator("textarea").fill("Issue reproduced and resolved.");
    await technicianDetails.getByRole("button", { name: "Post Comment", exact: true }).click();
    await expect(technicianDetails.getByText("Issue reproduced and resolved.", { exact: true })).toBeVisible();

    await technicianDetails.getByRole("button", { name: "Overview", exact: true }).click();
    await technicianDetails.locator("select").filter({ has: technician.locator("option", { hasText: "Resolved" }) })
      .selectOption("Resolved");
    const resolved = technician.waitForResponse(response => response.ok() && response.url().endsWith("/status"));
    await technicianDetails.getByRole("button", { name: "Update", exact: true }).click();
    await resolved;
    await expect(technicianDetails.getByText("Resolved", { exact: true }).first()).toBeVisible();
    await technicianDetails.getByRole("button", { name: "Attachments", exact: true }).click();
    await expect(technicianDetails.getByRole("listitem").filter({ hasText: "browser-fixture.txt" })
      .getByRole("button", { name: "Download", exact: true })).toBeVisible();
  } finally {
    await Promise.all([employee.close(), technician.close(), admin.close()]);
  }
});

test("management pages and Excel/PDF exports are available only to Admin", async ({ browser }) => {
  const admin = await browser.newPage({ baseURL, acceptDownloads: true });
  const employee = await browser.newPage({ baseURL });
  const technician = await browser.newPage({ baseURL });
  try {
    await login(admin, "admin");
    for (const [route, heading] of [["users", "User Management"], ["departments", "Departments"],
      ["analytics", "Technician Performance"], ["sla", "SLA Management"], ["reports", "Reports"]]) {
      await admin.goto("/" + route);
      await expect(admin.getByRole("heading", { name: heading, exact: true })).toBeVisible();
    }
    for (const [label, extension] of [["Excel", "xlsx"], ["PDF", "pdf"]]) {
      const downloaded = admin.waitForEvent("download");
      await admin.getByRole("button", { name: "Export to " + label, exact: true }).click();
      expect((await downloaded).suggestedFilename()).toBe("incidents." + extension);
    }
    for (const [user, role] of [[employee, "employee"], [technician, "tech"]]) {
      await login(user, role);
      for (const route of ["/users", "/departments", "/analytics", "/sla", "/reports"]) {
        await user.goto(route);
        await expect(user).toHaveURL(/\/dashboard$/);
      }
    }
  } finally {
    await Promise.all([admin.close(), employee.close(), technician.close()]);
  }
});
