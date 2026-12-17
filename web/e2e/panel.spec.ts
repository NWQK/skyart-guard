import { test, expect } from "@playwright/test";
test("Anonymous API and CSRF are protected", async ({ request }) => {
    expect((await request.get("/api/settings")).status()).toBe(401);
    expect((await request.post("/auth/demo")).status()).toBe(400);
    expect((await request.post("/auth/logout")).status()).toBe(401);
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
test("Delivery filters, license calendar and unsaved settings protection", async ({
    page,
    request,
}) => {
    expect((await request.get("/api/deliveries")).status()).toBe(401);
    await page.goto("/");
    await page.getByRole("button", { name: "Yerel demo oturumunu aç" }).click();
    await page
        .getByRole("button", { name: "Bildirim teslimatları", exact: true })
        .click();
    await expect(
        page.getByRole("heading", {
            name: "Bildirim teslimat geçmişi",
            exact: true,
        }),
    ).toBeVisible();
    await page.getByLabel("Durum", { exact: true }).selectOption("Paused");
    await page
        .getByLabel("Alıcı ara", { exact: true })
        .fill("no-such-recipient@example.com");
    await expect(
        page.getByText("Kayıt bulunamadı.", { exact: true }),
    ).toBeVisible();
    await page
        .getByRole("button", { name: "Özetler ve lisanslar", exact: true })
        .click();
    await page.getByLabel("Takvim ayı", { exact: true }).fill("2027-02");
    await expect(
        page.getByRole("heading", { name: "Lisans takvimi", exact: true }),
    ).toBeVisible();
    await expect(
        page.getByRole("cell", { name: "28.02.2027", exact: true }).first(),
    ).toBeVisible();
    const input = page
        .getByLabel("Aylık yenileme günü", { exact: true })
        .last();
    await input.fill("29");
    await expect(
        page.getByText("Kaydedilmemiş ayar değişiklikleri var.", {
            exact: false,
        }),
    ).toBeVisible();
    page.once("dialog", (d) => d.dismiss());
    await page
        .getByRole("button", { name: "Bildirim teslimatları", exact: true })
        .click();
    await expect(
        page.getByRole("heading", {
            name: "Özetler ve lisanslar",
            exact: true,
        }),
    ).toBeVisible();
    page.once("dialog", (d) => d.accept());
    await page
        .getByRole("button", { name: "Değişiklikleri geri al", exact: true })
        .click();
    await expect(input).toHaveValue("31");
    await page
        .getByLabel("Lisans takibini ve hatırlatmalarını etkinleştir", {
            exact: true,
        })
        .uncheck();
    await page
        .getByRole("button", { name: "Değişiklikleri kaydet", exact: true })
        .click();
    await expect(page.getByRole("status").first()).toContainText(
        "Ayarlar kaydedildi",
    );
    await page.reload();
    await page
        .getByRole("button", { name: "Özetler ve lisanslar", exact: true })
        .click();
    await expect(
        page.getByLabel("Lisans takibini ve hatırlatmalarını etkinleştir", {
            exact: true,
        }),
    ).not.toBeChecked();
    await page.screenshot({
        path: "artifacts/license-calendar-rc3.png",
        fullPage: true,
    });
});
test("Dependency health settings and demo network protection", async ({
    page,
    request,
}) => {
    expect((await request.get("/api/dependencies")).status()).toBe(401);
    await page.goto("/");
    await page.getByRole("button", { name: "Yerel demo oturumunu aç" }).click();
    await page
        .getByRole("button", { name: "Kütüphane güncelliği", exact: true })
        .click();
    await expect(
        page.getByRole("heading", {
            name: "Kütüphane güncelliği ve güvenlik",
            exact: true,
        }),
    ).toBeVisible();
    await page
        .getByLabel("Periyodik bağımlılık kontrolünü etkinleştir", {
            exact: true,
        })
        .check();
    await page
        .getByRole("button", { name: "Değişiklikleri kaydet", exact: true })
        .click();
    await page
        .getByRole("button", { name: "Şimdi kontrol et", exact: true })
        .click();
    await expect(page.getByRole("alert")).toContainText("Demo modunda");
    await page.getByLabel("Kontrol aralığı (saat)", { exact: true }).fill("12");
    await page
        .getByRole("button", { name: "Değişiklikleri kaydet", exact: true })
        .click();
    await expect(page.getByRole("status").first()).toContainText(
        "Ayarlar kaydedildi",
    );
    await page.reload();
    await page
        .getByRole("button", { name: "Kütüphane güncelliği", exact: true })
        .click();
    await expect(
        page.getByLabel("Kontrol aralığı (saat)", { exact: true }),
    ).toHaveValue("12");
    await page.screenshot({
        path: "artifacts/dependency-health-rc4.png",
        fullPage: true,
    });
});

test("Security center previews without intervention and lists access metadata", async ({page}) => {
    await page.goto("/");
    await page.getByRole("button", { name: "Yerel demo oturumunu aç" }).click();
    await page.getByRole("button", {name:"Erişim ve kurtarma", exact:true}).click();
    await expect(page.getByRole("heading", {name:"Panel erişim kayıtları"})).toBeVisible();
    await page.getByRole("button", {name:"Taslakla ön izleme yap"}).click();
    await expect(page.getByText(/Salt ön izleme: hesap/)).toBeVisible();
    await expect(page.getByText(/donanım kimliğini kanıtlamaz/)).toBeVisible();
    await expect(page.getByRole("cell",{name:/demo-admin/}).first()).toBeVisible();
    const recipients = page.getByLabel("IT alıcıları (virgülle ayırın)");
    await recipients.fill("it@example.com, ");
    await expect(recipients).toHaveValue("it@example.com, ");
    await recipients.pressSequentially("second@example.com");
    await expect(recipients).toHaveValue("it@example.com, second@example.com");
    const csrf = await page.request.get("/auth/csrf");
    const token = (await csrf.json()).token;
    const tooLarge = await page.request.post("/api/response/preview", {headers:{"X-CSRF-TOKEN":token},data:{at:new Date().toISOString(), settings:null, padding:"x".repeat(150000)}});
    expect(tooLarge.status()).toBe(413);

});
