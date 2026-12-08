import { useEffect, useState } from "react";
import { request, time } from "./api";
import type { Settings, LicenseSchedule, DigestSchedule } from "./api";
const emails = (s: string) =>
    s
        .split(/[,;\n]/)
        .map((x) => x.trim())
        .filter(Boolean);
const weekdays = [
    "Pazar",
    "Pazartesi",
    "Salı",
    "Çarşamba",
    "Perşembe",
    "Cuma",
    "Cumartesi",
];
export function Operations({
    settings,
    update,
    onError,
}: {
    settings: Settings;
    update: (s: Settings) => void;
    onError: (s: string) => void;
}) {
    const [renewals, setRenewals] = useState<
        { scheduleId: string; period: string; at: string; actor: string }[]
    >([]);
    const [period, setPeriod] = useState(
        new Intl.DateTimeFormat("sv-SE", {
            timeZone: "Europe/Istanbul",
            year: "numeric",
            month: "2-digit",
        }).format(new Date()),
    );
    const [notice, setNotice] = useState("");
    const load = () =>
        request<typeof renewals>("/api/licenses/renewals")
            .then(setRenewals)
            .catch((e) => onError(e.message));
    useEffect(() => {
        void load();
    }, []);
    function license(id: string, patch: Partial<LicenseSchedule>) {
        update({
            ...settings,
            licenses: settings.licenses.map((l) =>
                l.id === id ? { ...l, ...patch } : l,
            ),
        });
    }
    function digest(id: string, patch: Partial<DigestSchedule>) {
        update({
            ...settings,
            digests: settings.digests.map((l) =>
                l.id === id ? { ...l, ...patch } : l,
            ),
        });
    }
    async function renewed(id: string) {
        if (
            !confirm(
                `${period} dönemi için partner yenilemesinin yapıldığını elle onaylıyor musunuz? Bekleyen hatırlatmalar iptal edilir.`,
            )
        )
            return;
        try {
            await request(`/api/licenses/${id}/renew`, "POST", { period });
            await load();
            setNotice(
                "Dönem yenilendi olarak kaydedildi. Microsoft veya partner doğrulaması yapılmadı.",
            );
        } catch (e) {
            onError((e as Error).message);
        }
    }
    return (
        <div className="operations">
            {notice && (
                <p role="status" className="notice">
                    {notice}
                </p>
            )}
            <section className="panel">
                <h2>Aylık lisans hatırlatmaları</h2>
                <label>
                    <input
                        type="checkbox"
                        checked={settings.licenseMonitoringEnabled}
                        onChange={(e) =>
                            update({
                                ...settings,
                                licenseMonitoringEnabled: e.target.checked,
                            })
                        }
                    />
                    Lisans takibini ve hatırlatmalarını etkinleştir
                </label>
                <p>
                    {settings.licenseMonitoringEnabled
                        ? "Lisans takibi açık. Ayarları kaydettiğinizde uygulanır."
                        : "Lisans takibi kapalı. Lisans mesajları bekletilir; güvenlik bildirimleri çalışmaya devam eder. Daha önce gönderime başlamış ileti geri çağrılamaz."}
                </p>
                <p>
                    Tarihler elle girilir. Türkiye saatine göre 7 ve 5 gün önce
                    gönderilir; 31 gibi günler kısa aylarda son güne çekilir.
                    Kaçırılan hatırlatmalardan yalnızca güncel olan gönderilir.
                    Bu özellik lisans yenilemez.
                </p>
                <button
                    className="button secondary"
                    onClick={() =>
                        update({
                            ...settings,
                            licenses: [
                                ...settings.licenses,
                                {
                                    id: crypto.randomUUID(),
                                    name: "Microsoft 365",
                                    enabled: true,
                                    renewalDay: 1,
                                    recipients: [],
                                    backup: false,
                                },
                            ],
                        })
                    }
                >
                    Lisans hatırlatması ekle
                </button>
                {settings.licenses.map((l) => (
                    <article className="operation-card" key={l.id}>
                        <label>
                            Ad
                            <input
                                value={l.name}
                                onChange={(e) =>
                                    license(l.id, { name: e.target.value })
                                }
                            />
                        </label>
                        <label>
                            Aylık yenileme günü
                            <input
                                type="number"
                                min={1}
                                max={31}
                                value={l.renewalDay}
                                onChange={(e) =>
                                    license(l.id, {
                                        renewalDay: +e.target.value,
                                    })
                                }
                            />
                        </label>
                        <label>
                            Satın alma alıcıları
                            <input
                                placeholder="satinalma@firma.com, it@firma.com"
                                value={l.recipients.join(", ")}
                                onChange={(e) =>
                                    license(l.id, {
                                        recipients: emails(e.target.value),
                                    })
                                }
                            />
                        </label>
                        <label>
                            <input
                                type="checkbox"
                                checked={l.enabled}
                                onChange={(e) =>
                                    license(l.id, { enabled: e.target.checked })
                                }
                            />
                            Etkin
                        </label>
                        <label>
                            <input
                                type="checkbox"
                                checked={l.backup}
                                onChange={(e) =>
                                    license(l.id, { backup: e.target.checked })
                                }
                            />
                            Yedek SMTP kanalı
                        </label>
                        <button
                            className="button secondary"
                            onClick={() =>
                                update({
                                    ...settings,
                                    licenses: settings.licenses.filter(
                                        (x) => x.id !== l.id,
                                    ),
                                })
                            }
                        >
                            Sil
                        </button>
                        <div className="renewal">
                            <label>
                                Yenilenen dönem
                                <input
                                    type="month"
                                    value={period}
                                    onChange={(e) => setPeriod(e.target.value)}
                                />
                            </label>
                            <button
                                className="button secondary"
                                onClick={() => void renewed(l.id)}
                            >
                                Bu dönem yenilendi
                            </button>
                            <small>
                                Önce ayarları kaydedin. Yanlış onayları geri
                                almak bu sürümde desteklenmez.
                            </small>
                        </div>
                        {renewals
                            .filter((r) => r.scheduleId === l.id)
                            .slice(0, 3)
                            .map((r) => (
                                <p key={r.period}>
                                    {r.period}: elle yenilendi · {time(r.at)}
                                </p>
                            ))}
                    </article>
                ))}
            </section>
            <section className="panel">
                <h2>Lisans takvimi</h2>
                <label>
                    Takvim ayı
                    <input
                        type="month"
                        value={period}
                        onChange={(e) => setPeriod(e.target.value)}
                    />
                </label>
                <div className="table-scroll">
                    <table>
                        <thead>
                            <tr>
                                <th>Lisans</th>
                                <th>Yenileme</th>
                                <th>7 gün önce</th>
                                <th>5 gün önce</th>
                                <th>Durum</th>
                            </tr>
                        </thead>
                        <tbody>
                            {settings.licenses.map((l) => {
                                const [y, m] = period.split("-").map(Number);
                                if (!y || !m) return null;
                                const day = Math.min(
                                    l.renewalDay,
                                    new Date(Date.UTC(y, m, 0)).getUTCDate(),
                                );
                                const date = new Date(Date.UTC(y, m - 1, day));
                                const label = (d: Date) =>
                                    d.toLocaleDateString("tr-TR", {
                                        timeZone: "UTC",
                                    });
                                const renewed = renewals.some(
                                    (r) =>
                                        r.scheduleId === l.id &&
                                        r.period === period,
                                );
                                return (
                                    <tr key={l.id}>
                                        <td>{l.name}</td>
                                        <td>{label(date)}</td>
                                        <td>
                                            {label(
                                                new Date(+date - 7 * 86400000),
                                            )}
                                        </td>
                                        <td>
                                            {label(
                                                new Date(+date - 5 * 86400000),
                                            )}
                                        </td>
                                        <td>
                                            {renewed
                                                ? "Yenilendi"
                                                : !settings.licenseMonitoringEnabled ||
                                                    !l.enabled
                                                  ? "Takip kapalı"
                                                  : "Planlandı"}
                                        </td>
                                    </tr>
                                );
                            })}
                        </tbody>
                    </table>
                </div>
            </section>
            <section className="panel">
                <h2>Günlük / haftalık yönetici özeti</h2>
                <p>
                    Türkiye saati kullanılır. Günlük özet önceki 24 saati,
                    haftalık özet önceki 7 günü kapsar. Olaylar son görülme
                    zamanına göre sayılır; tek bir olay birden fazla dönemde
                    yeniden görülebilir. Kesintiden sonra yalnızca son
                    tamamlanan dönem hazırlanır.
                </p>
                <button
                    className="button secondary"
                    onClick={() =>
                        update({
                            ...settings,
                            digests: [
                                ...settings.digests,
                                {
                                    id: crypto.randomUUID(),
                                    name: "Yönetici özeti",
                                    enabled: true,
                                    weekly: false,
                                    weekday: "Monday",
                                    hour: 9,
                                    recipients: [],
                                    userIds: [],
                                    kinds: [],
                                    backup: false,
                                },
                            ],
                        })
                    }
                >
                    Özet ekle
                </button>
                {settings.digests.map((d) => (
                    <article className="operation-card" key={d.id}>
                        <label>
                            Özet adı
                            <input
                                value={d.name}
                                onChange={(e) =>
                                    digest(d.id, { name: e.target.value })
                                }
                            />
                        </label>
                        <label>
                            Sıklık
                            <select
                                value={d.weekly ? "weekly" : "daily"}
                                onChange={(e) =>
                                    digest(d.id, {
                                        weekly: e.target.value === "weekly",
                                    })
                                }
                            >
                                <option value="daily">Günlük</option>
                                <option value="weekly">Haftalık</option>
                            </select>
                        </label>
                        {d.weekly && (
                            <label>
                                Gün
                                <select
                                    value={d.weekday}
                                    onChange={(e) =>
                                        digest(d.id, {
                                            weekday: e.target.value,
                                        })
                                    }
                                >
                                    {[
                                        "Sunday",
                                        "Monday",
                                        "Tuesday",
                                        "Wednesday",
                                        "Thursday",
                                        "Friday",
                                        "Saturday",
                                    ].map((x, i) => (
                                        <option key={x} value={x}>
                                            {weekdays[i]}
                                        </option>
                                    ))}
                                </select>
                            </label>
                        )}
                        <label>
                            Saat (Türkiye)
                            <input
                                type="number"
                                min={0}
                                max={23}
                                value={d.hour}
                                onChange={(e) =>
                                    digest(d.id, { hour: +e.target.value })
                                }
                            />
                        </label>
                        <label>
                            Alıcılar
                            <input
                                value={d.recipients.join(", ")}
                                onChange={(e) =>
                                    digest(d.id, {
                                        recipients: emails(e.target.value),
                                    })
                                }
                            />
                        </label>
                        <label>
                            Hesap nesne kimlikleri (boş = tümü)
                            <input
                                value={d.userIds.join(", ")}
                                onChange={(e) =>
                                    digest(d.id, {
                                        userIds: emails(e.target.value),
                                    })
                                }
                            />
                        </label>
                        <label>
                            Olay türleri (boş = tümü)
                            <select
                                multiple
                                value={d.kinds}
                                onChange={(e) =>
                                    digest(d.id, {
                                        kinds: Array.from(
                                            e.target.selectedOptions,
                                            (x) => x.value,
                                        ),
                                    })
                                }
                            >
                                {Object.entries(kinds).map(([k, v]) => (
                                    <option key={k} value={k}>
                                        {v}
                                    </option>
                                ))}
                            </select>
                        </label>
                        <label>
                            <input
                                type="checkbox"
                                checked={d.enabled}
                                onChange={(e) =>
                                    digest(d.id, { enabled: e.target.checked })
                                }
                            />
                            Etkin
                        </label>
                        <label>
                            <input
                                type="checkbox"
                                checked={d.backup}
                                onChange={(e) =>
                                    digest(d.id, { backup: e.target.checked })
                                }
                            />
                            Yedek kanal (sadece sayılar)
                        </label>
                        <button
                            className="button secondary"
                            onClick={() =>
                                update({
                                    ...settings,
                                    digests: settings.digests.filter(
                                        (x) => x.id !== d.id,
                                    ),
                                })
                            }
                        >
                            Sil
                        </button>
                    </article>
                ))}
            </section>
            <section className="panel">
                <h2>Olay süresi aşımı</h2>
                <p>
                    Sorumlu ve son tarih olay detayından atanır. Çözülmemiş olay
                    geciktiğinde her atama için bir kez bildirim üretilir.
                    Sorumluya atama e-postası Microsoft kanalından gider; bu
                    işlem panel erişim yetkisi vermez.
                </p>
                <label>
                    Gecikme bildirim alıcıları
                    <input
                        value={settings.escalationRecipients.join(", ")}
                        onChange={(e) =>
                            update({
                                ...settings,
                                escalationRecipients: emails(e.target.value),
                            })
                        }
                    />
                </label>
                <label>
                    <input
                        type="checkbox"
                        checked={settings.escalationBackup}
                        onChange={(e) =>
                            update({
                                ...settings,
                                escalationBackup: e.target.checked,
                            })
                        }
                    />
                    Gecikme bildirimlerinde yedek SMTP kullan
                </label>
            </section>
        </div>
    );
}
import { kinds } from "./api";
export function ConnectionCenter({
    onError,
}: {
    onError: (s: string) => void;
}) {
    const [results, setResults] = useState<
            {
                name: string;
                status: string;
                detail: string;
                milliseconds: number;
            }[]
        >([]),
        [busy, setBusy] = useState(false),
        [recipient, setRecipient] = useState(""),
        [backup, setBackup] = useState(false),
        [notice, setNotice] = useState("");
    async function test() {
        setBusy(true);
        try {
            setResults(await request("/api/connections/test", "POST"));
        } catch (e) {
            onError((e as Error).message);
        } finally {
            setBusy(false);
        }
    }
    async function mail() {
        if (
            !confirm(
                `${recipient} adresine gerçek test e-postası gönderilecek. Devam edilsin mi?`,
            )
        )
            return;
        setBusy(true);
        try {
            const r = await request<{ message: string }>(
                "/api/connections/mail",
                "POST",
                { recipient, backup },
            );
            setNotice(r.message);
        } catch (e) {
            onError((e as Error).message);
        } finally {
            setBusy(false);
        }
    }
    return (
        <div className="operations">
            <section className="panel">
                <h2>Bağlantı test merkezi</h2>
                <p>
                    Testler yönetici işlemi olarak denetim kaydına yazılır.
                    Hesap kapatma veya oturum iptali yapılmaz. Demo modunda
                    Microsoft ve e-posta testleri atlanır.
                </p>
                <button
                    className="button primary"
                    disabled={busy}
                    onClick={() => void test()}
                >
                    {busy ? "Test ediliyor…" : "Bağlantıları test et"}
                </button>
                {results.map((r) => (
                    <article className="operation-card" key={r.name}>
                        <h3>
                            {r.name} ·{" "}
                            {
                                (
                                    {
                                        Passed: "Başarılı",
                                        Failed: "Başarısız",
                                        Skipped: "Atlandı",
                                        Unverified: "Doğrulanmadı",
                                    } as Record<string, string>
                                )[r.status]
                            }
                        </h3>
                        <p>{r.detail}</p>
                        <small>{r.milliseconds} ms</small>
                    </article>
                ))}
            </section>
            <section className="panel">
                <h2>Gerçek test e-postası</h2>
                <p>
                    Bu düğme seçilen alıcıya içeriksiz bir bağlantı testi
                    iletisi gönderir. Sağlayıcının kabul etmesi gelen kutusuna
                    teslimi garanti etmez.
                </p>
                <label>
                    Test alıcısı
                    <input
                        type="email"
                        value={recipient}
                        onChange={(e) => setRecipient(e.target.value)}
                    />
                </label>
                <label>
                    <input
                        type="checkbox"
                        checked={backup}
                        onChange={(e) => setBackup(e.target.checked)}
                    />
                    Yedek SMTP
                </label>
                <button
                    className="button secondary"
                    disabled={busy || !recipient}
                    onClick={() => void mail()}
                >
                    Test e-postası gönder
                </button>
                {notice && <p role="status">{notice}</p>}
            </section>
        </div>
    );
}
