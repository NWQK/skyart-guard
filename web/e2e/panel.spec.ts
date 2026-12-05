import { test, expect } from "@playwright/test";
test("Anonymous API and CSRF are protected", async ({ request }) => {
    expect((await request.get("/api/settings")).status()).toBe(401);
    expect((await request.post("/auth/demo")).status()).toBe(400);
    expect((await request.post("/api/connections/test")).status()).toBe(401);
    expect((await request.get("/api/licenses/renewals")).status()).toBe(401);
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
test("Operations: license and digest configuration, connection diagnostics", async ({
    page,
}) => {
    const errors: string[] = [];
    page.on("pageerror", (e) => errors.push(e.message));
    await page.goto("/");
    await page.getByRole("button", { name: "Yerel demo oturumunu aç" }).click();
    await page
        .getByRole("button", { name: "Özetler ve lisanslar", exact: true })
        .click();
    await page
        .getByRole("button", { name: "Lisans hatırlatması ekle" })
        .click();
    await page
        .getByLabel("Aylık yenileme günü", { exact: true })
        .last()
        .fill("31");
    await page
        .getByPlaceholder("satinalma@firma.com, it@firma.com")
        .last()
        .fill("purchase@example.com");
    await page.getByRole("button", { name: "Özet ekle", exact: true }).click();
    await page
        .getByLabel("Alıcılar", { exact: true })
        .last()
        .fill("manager@example.com");
    await page.getByRole("button", { name: "Değişiklikleri kaydet" }).click();
    await expect(page.getByRole("status").first()).toContainText(
        "Ayarlar kaydedildi",
    );
    await page.reload();
    await page
        .getByRole("button", { name: "Özetler ve lisanslar", exact: true })
        .click();
    await expect(
        page.getByLabel("Aylık yenileme günü", { exact: true }).last(),
    ).toHaveValue("31");
    await page
        .getByRole("button", { name: "Bağlantı testleri", exact: true })
        .click();
    await page
        .getByRole("button", { name: "Bağlantıları test et", exact: true })
        .click();
    await expect(
        page.getByRole("heading", {
            name: "PostgreSQL · Başarılı",
            exact: true,
        }),
    ).toBeVisible();
    await expect(
        page.getByRole("heading", {
            name: "Microsoft Graph · Atlandı",
            exact: true,
        }),
    ).toBeVisible();
    await page.screenshot({
        path: "artifacts/connections-desktop.png",
        fullPage: true,
    });
    await page
        .getByRole("button", { name: "Özetler ve lisanslar", exact: true })
        .click();
    await page.screenshot({
        path: "artifacts/operations-desktop.png",
        fullPage: true,
    });
    await page.setViewportSize({ width: 390, height: 844 });
    expect(
        await page.evaluate(
            () => document.documentElement.scrollWidth <= innerWidth,
        ),
    ).toBeTruthy();
    expect(errors).toEqual([]);
});
