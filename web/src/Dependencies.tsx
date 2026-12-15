import { useEffect, useState } from "react";
import { request, time } from "./api";
import type { Settings } from "./api";
type Report = {
    checkedAt: string;
    vulnerabilityScanComplete: boolean;
    packages: {
        component: {
            ecosystem: string;
            name: string;
            version: string;
            direct: boolean;
            buildOnly: boolean;
        };
        latest?: string;
        updateAvailable: boolean;
        error?: string;
    }[];
    findings: {
        advisoryId: string;
        package: string;
        version: string;
        severity: string;
        summary: string;
        url: string;
    }[];
    errors: string[];
};
export function Dependencies({
    settings,
    update,
    onError,
}: {
    settings: Settings;
    update: (s: Settings) => void;
    onError: (s: string) => void;
}) {
    const [report, setReport] = useState<Report | null>(null),
        [notice, setNotice] = useState(""),
        [filter, setFilter] = useState("");
    useEffect(() => {
        let active = true;
        const load = () =>
            request<Report | null>("/api/dependencies")
                .then((r) => {
                    if (active) setReport(r);
                })
                .catch((e) => {
                    if (active) onError(e.message);
                });
        void load();
        const t = setInterval(load, 15000);
        return () => {
            active = false;
            clearInterval(t);
        };
    }, []);
    async function check() {
        try {
            await request("/api/dependencies/check", "POST");
            setNotice(
                "Kontrol isteği alındı. Sonuç hazır olduğunda bu ekran yenilenir.",
            );
        } catch (e) {
            onError((e as Error).message);
        }
    }
    const rows =
        report?.packages.filter(
            (p) =>
                !filter ||
                `${p.component.name} ${p.component.ecosystem}`
                    .toLowerCase()
                    .includes(filter.toLowerCase()),
        ) ?? [];
    return (
        <div className="operations">
            <section className="panel">
                <h2>Kütüphane güncelliği ve güvenlik</h2>
                <p>
                    Kurulu sürümün paket kataloğu NuGet/npm ve OSV güvenlik
                    kayıtlarıyla karşılaştırılır. Paket adları/sürümleri dış
                    kaynaklara gönderilir; şirket logları, hesaplar veya sırlar
                    gönderilmez. Çalışan uygulama otomatik güncellenmez.
                </p>
                <label>
                    <input
                        type="checkbox"
                        checked={settings.updateChecksEnabled}
                        onChange={(e) =>
                            update({
                                ...settings,
                                updateChecksEnabled: e.target.checked,
                            })
                        }
                    />
                    Periyodik bağımlılık kontrolünü etkinleştir
                </label>
                <label>
                    Kontrol aralığı (saat)
                    <input
                        type="number"
                        min={1}
                        max={168}
                        value={settings.updateCheckHours}
                        onChange={(e) =>
                            update({
                                ...settings,
                                updateCheckHours: +e.target.value,
                            })
                        }
                    />
                </label>
                <p>
                    Ayarları üstteki düğmeden kaydedin. Varsayılan 24 saattir.
                    Güvenlik bulguları High seviyeli “Bağımlılık güvenlik
                    uyarısı” olarak IT alıcı kurallarına göre yönlendirilir. OSV
                    önem derecesi bu ekranda ayrıca doğrulanmadığı için
                    ihtiyatlı High yönlendirmesi gerçek CVSS puanı anlamına
                    gelmez.
                </p>
                <button
                    className="button secondary"
                    onClick={() => void check()}
                    disabled={!settings.updateChecksEnabled}
                >
                    Şimdi kontrol et
                </button>
                {notice && <p role="status">{notice}</p>}
                <p>
                    Son kontrol:{" "}
                    <strong>
                        {report
                            ? time(report.checkedAt)
                            : "Henüz kontrol edilmedi"}
                    </strong>
                </p>
                {!report ? (
                    <p>
                        Henüz sonuç yok. Demo ortamında gerçek dış kaynak
                        kontrolü yapılmaz.
                    </p>
                ) : (
                    <>
                        <p role="status">
                            {!report.vulnerabilityScanComplete
                                ? "Güvenlik taraması tamamlanamadı; güvenli sonucu çıkarılamaz."
                                : report.findings.length
                                  ? `${report.findings.length} etkilenen paket / duyuru eşleşmesi var.`
                                  : "Bu kontrolde bilinen güvenlik açığı eşleşmesi bulunmadı."}{" "}
                            {
                                report.packages.filter((p) => p.updateAvailable)
                                    .length
                            }{" "}
                            paket için daha yeni sürüm var.
                        </p>
                        {report.errors.map((e, n) => (
                            <p className="error" key={n}>
                                {e}
                            </p>
                        ))}
                    </>
                )}
            </section>
            {!!report?.findings.length && (
                <section className="panel">
                    <h2>Güvenlik bulguları</h2>
                    {report.findings.map((f, n) => (
                        <article className="operation-card" key={n}>
                            <h3>
                                {f.package} {f.version}
                            </h3>
                            <strong>
                                {f.advisoryId} ·{" "}
                                {f.severity === "Unknown"
                                    ? "Önem derecesi ayrıca incelenmeli"
                                    : f.severity}
                            </strong>
                            <p>{f.summary}</p>
                            <a href={f.url} target="_blank" rel="noreferrer">
                                Güvenlik duyurusunu aç
                            </a>
                        </article>
                    ))}
                </section>
            )}
            <section className="panel">
                <h2>Kurulu paketler</h2>
                <label>
                    Paket ara
                    <input
                        value={filter}
                        onChange={(e) => setFilter(e.target.value)}
                    />
                </label>
                <div className="table-scroll">
                    <table>
                        <thead>
                            <tr>
                                <th>Paket</th>
                                <th>Kaynak / kullanım</th>
                                <th>Kurulu</th>
                                <th>Son kararlı</th>
                                <th>Durum</th>
                            </tr>
                        </thead>
                        <tbody>
                            {rows.map((p, n) => (
                                <tr key={n}>
                                    <td>{p.component.name}</td>
                                    <td>
                                        {p.component.ecosystem} ·{" "}
                                        {p.component.direct
                                            ? "Doğrudan"
                                            : "Dolaylı"}
                                        {p.component.buildOnly
                                            ? " · Build/test"
                                            : ""}
                                    </td>
                                    <td>{p.component.version}</td>
                                    <td>{p.latest ?? "—"}</td>
                                    <td>
                                        {p.error
                                            ? "Doğrulanamadı: " + p.error
                                            : p.updateAvailable
                                              ? "Yeni sürüm var"
                                              : "Yeni sürüm bulunmadı"}
                                    </td>
                                </tr>
                            ))}
                        </tbody>
                    </table>
                </div>
                <p>
                    Major sürüm farkı otomatik yükseltme önerisi değildir;
                    uyumluluk testi gerekir. Bu kontrol Windows/PostgreSQL/Entra
                    yapılandırma denetimi veya exploit testi değildir.
                </p>
            </section>
        </div>
    );
}
