import { test, expect } from "@playwright/test";
test("Anonymous API and CSRF are protected", async ({ request }) => {
    expect((await request.get("/api/settings")).status()).toBe(401);
    expect((await request.post("/auth/demo")).status()).toBe(400);
});
test("Demo panel: rules, notifications, audit and responsive layout", async ({
    page,
}) => {
    const errors: string[] = [];
    page.on("pageerror", (e) => errors.push(e.message));
    await page.goto("/");
    await page.getByRole("button", { name: "Yerel demo oturumunu aç" }).click();
    await expect(
        page.getByRole("heading", { name: "Genel bakış", exact: true }),
    ).toBeVisible();
    await page
        .getByRole("button", { name: "Tespit kuralları", exact: true })
        .click();
    await expect(
        page.getByRole("heading", {
            name: "Hesaba yoğun başarısız giriş",
            exact: true,
        }),
    ).toBeVisible();
    await page
        .getByRole("button", { name: "Bildirimler", exact: true })
        .click();
    await page.getByRole("button", { name: "Alıcı kuralı ekle" }).click();
    await page.getByPlaceholder("it@firma.com").last().fill("it@example.com");
    await page.getByRole("button", { name: "Değişiklikleri kaydet" }).click();
    await expect(page.getByRole("status")).toContainText("Ayarlar kaydedildi");
    await page
        .getByRole("button", { name: "Denetim geçmişi", exact: true })
        .click();
    await expect(
        page.getByText("settings.update", { exact: true }).first(),
    ).toBeVisible();
    await page
        .getByRole("button", { name: "Genel bakış", exact: true })
        .click();
    await page.screenshot({
        path: "artifacts/dashboard-desktop.png",
        fullPage: true,
    });
    await page.setViewportSize({ width: 390, height: 844 });
    await page.screenshot({
        path: "artifacts/dashboard-mobile.png",
        fullPage: true,
    });
    expect(
        await page.evaluate(
            () => document.documentElement.scrollWidth <= innerWidth,
        ),
    ).toBeTruthy();
    expect(errors).toEqual([]);
});
