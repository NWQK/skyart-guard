import React, { useEffect, useState } from "react";
import { createRoot } from "react-dom/client";
import {
    Shield,
    LayoutDashboard,
    Activity,
    SlidersHorizontal,
    Bell,
    Server,
    ScrollText,
    Search,
    ChevronRight,
    ArrowUpRight,
    RefreshCw,
    LogOut,
    Menu,
    X,
    Check,
    AlertTriangle,
    ShieldAlert,
    Monitor,
    Users,
    Clock,
    Plus,
    Trash2,
    Save,
    LockKeyhole,
    Radio,
    CheckCircle2,
    Mail,
    PauseCircle,
    ExternalLink,
} from "lucide-react";
import { request, time, kinds, levels, statuses } from "./api";
import type { Incident, Log, Rule, Route, Settings, Dashboard } from "./api";
import "./styles.css";
import { SecurityCenter } from "./SecurityCenter";
import { Dependencies } from "./Dependencies";
import { Deliveries } from "./Deliveries";
import { Operations, ConnectionCenter } from "./Operations";
type Auth = {
    authenticated: boolean;
    name?: string;
    roles: string[];
    demo: boolean;
    scope?: string[];
};
type Page<T> = { items: T[]; total: number; number: number; size: number };
const nav = [
    ["overview", "Genel bakış", LayoutDashboard],
    ["incidents", "Güvenlik olayları", ShieldAlert],
    ["logs", "Giriş kayıtları", Activity],
    ["rules", "Tespit kuralları", SlidersHorizontal],
    ["notifications", "Bildirimler", Bell],
    ["deliveries", "Bildirim teslimatları", Mail],
    ["operations", "Özetler ve lisanslar", Clock],
    ["connections", "Bağlantı testleri", Radio],
    ["audit", "Denetim geçmişi", ScrollText],
    ["dependencies", "Kütüphane güncelliği", Shield],
    ["security", "Erişim ve kurtarma", LockKeyhole],
    ["system", "Sistem ve güvenlik", Server],
] as const;
function App() {
    const [auth, setAuth] = useState<Auth | null>(null),
        [tab, setTab] = useState("overview"),
        [mobile, setMobile] = useState(false),
        [error, setError] = useState(""),
        [notice, setNotice] = useState(""),
        [dashboard, setDashboard] = useState<Dashboard | null>(null),
        [settings, setSettings] = useState<Settings | null>(null),
        [savedSettings, setSavedSettings] = useState<Settings | null>(null),
        [selected, setSelected] = useState<Incident | null>(null),
        [busy, setBusy] = useState(false);
    const admin = auth?.roles.includes("Skyart.Admin") ?? false;
    const settingsRef = React.useRef(settings);
    const savedRef = React.useRef(savedSettings);
    settingsRef.current = settings;
    savedRef.current = savedSettings;
    const dirty =
        settings != null &&
        savedSettings != null &&
        JSON.stringify(settings) !== JSON.stringify(savedSettings);
    const dirtyRef = React.useRef(dirty);
    dirtyRef.current = dirty;
    useEffect(() => {
        const leave = (e: BeforeUnloadEvent) => {
            if (dirtyRef.current) {
                e.preventDefault();
                e.returnValue = "";
            }
        };
        window.addEventListener("beforeunload", leave);
        return () => window.removeEventListener("beforeunload", leave);
    }, []);
    async function refresh() {
        try {
            setDashboard(await request("/api/dashboard"));
            if (admin) {
                const fresh = await request<Settings>("/api/settings");
                const hasDraft =
                    settingsRef.current &&
                    savedRef.current &&
                    JSON.stringify(settingsRef.current) !==
                        JSON.stringify(savedRef.current);
                if (!hasDraft) {
                    setSettings(fresh);
                    setSavedSettings(fresh);
                }
            }
        } catch (e) {
            setError((e as Error).message);
        }
    }
    useEffect(() => {
        request<Auth>("/auth/info")
            .then(setAuth)
            .catch((e) => setError(e.message));
        const expired = () =>
            setAuth((a) => (a ? { ...a, authenticated: false } : a));
        window.addEventListener("session-expired", expired);
        return () => window.removeEventListener("session-expired", expired);
    }, []);
    useEffect(() => {
        if (auth?.authenticated) {
            void refresh();
            const t = setInterval(refresh, 30000);
            return () => clearInterval(t);
        }
    }, [auth?.authenticated, admin]);
    async function save(s: Settings) {
        setBusy(true);
        try {
            const next = await request<Settings>("/api/settings", "PUT", s);
            setSettings((current) =>
                JSON.stringify(current) === JSON.stringify(s)
                    ? next
                    : current
                      ? { ...current, version: next.version }
                      : next,
            );
            setSavedSettings(next);
            setNotice("Ayarlar kaydedildi. Sonraki toplama turunda uygulanır.");
            setError("");
        } catch (e) {
            setError((e as Error).message);
        } finally {
            setBusy(false);
        }
    }
    async function toggleStop() {
        if (!settings) return;
        if (
            settings.emergencyStop &&
            !confirm(
                "Müdahaleleri etkinleştirmek istiyor musunuz? Kural modları ve güvenlik sınırları uygulanmaya devam eder.",
            )
        )
            return;
        await save({ ...settings, emergencyStop: !settings.emergencyStop });
    }
    if (!auth)
        return (
            <div className="loading">
                <Shield size={40} />
                <p>Güvenlik merkezi yükleniyor…</p>
                {error && <p>{error}</p>}
            </div>
        );
    if (!auth.authenticated)
        return (
            <main className="login">
                <div className="login-brand">
                    <img src="/skyart-logo.svg" alt="Skyart" />
                    <span>GUARD</span>
                </div>
                <div className="login-card">
                    <div className="icon-box">
                        <Shield size={30} />
                    </div>
                    <span className="eyebrow">SKYART GÜVENLİK MERKEZİ</span>
                    <h1>
                        Görünürlükten
                        <br />
                        güvenli müdahaleye.
                    </h1>
                    <p>
                        Microsoft 365 hesaplarınızı, giriş hareketlerini ve
                        güvenlik olaylarını tek merkezden izleyin.
                    </p>
                    <a className="button primary" href="/auth/login">
                        <LockKeyhole size={18} />
                        Şirket hesabıyla giriş
                        <ArrowUpRight size={18} />
                    </a>
                    {auth.demo && (
                        <button
                            className="button secondary"
                            onClick={async () => {
                                try {
                                    await request("/auth/demo", "POST");
                                    setAuth(await request("/auth/info"));
                                } catch (e) {
                                    setError((e as Error).message);
                                }
                            }}
                        >
                            Yerel demo oturumunu aç
                        </button>
                    )}
                    {error && <div className="error">{error}</div>}
                    <small>
                        <LockKeyhole size={13} />
                        Yetkili şirket personeli içindir · Güvenli oturum
                    </small>
                </div>
                <footer>
                    SKYART GUARD <span>Microsoft 365 Security Operations</span>
                </footer>
            </main>
        );
    const current = nav.find((x) => x[0] === tab)!;
    return (
        <div className="shell">
            <aside className={mobile ? "sidebar open" : "sidebar"}>
                <a
                    className="brand"
                    href="#"
                    onClick={() => setTab("overview")}
                >
                    <img src="/skyart-logo.svg" alt="Skyart" />
                    <span>
                        GUARD <Shield size={16} />
                    </span>
                </a>
                <div className="workspace">
                    <div className="avatar square">S</div>
                    <div>
                        <strong>Skyart</strong>
                        <span>Güvenlik çalışma alanı</span>
                    </div>
                    <ChevronRight size={16} />
                </div>
                <div className="nav-label">ÇALIŞMA ALANI</div>
                <nav>
                    {nav
                        .filter(
                            (x) =>
                                admin ||
                                ![
                                    "rules",
                                    "notifications",
                                    "deliveries",
                                    "operations",
                                    "connections",
                                    "dependencies",
                                    "security",
                                    "audit",
                                    "system",
                                ].includes(x[0]),
                        )
                        .map(([key, label, Icon]) => (
                            <button
                                key={key}
                                className={tab === key ? "active" : ""}
                                onClick={() => {
                                    if (
                                        dirty &&
                                        !confirm(
                                            "Kaydedilmemiş değişiklikler var. Taslağınız korunarak diğer ekrana geçilsin mi?",
                                        )
                                    )
                                        return;
                                    setTab(key);
                                    setMobile(false);
                                }}
                            >
                                <Icon size={19} />
                                {label}
                                {key === "incidents" &&
                                    dashboard &&
                                    dashboard.open > 0 && (
                                        <b>{dashboard.open}</b>
                                    )}
                            </button>
                        ))}
                </nav>
                <div className="sidebar-bottom">
                    <div className="connection">
                        <i
                            className={
                                dashboard?.health.lastError
                                    ? "dot amber"
                                    : "dot"
                            }
                        />
                        <span>
                            {auth.demo
                                ? "Demo veri kaynağı"
                                : dashboard?.health.lastError
                                  ? "Kaynak kontrol edilmeli"
                                  : "Microsoft 365 bağlantısı"}
                            <small>
                                {auth.demo
                                    ? "Gerçek hesaplara işlem yapılmaz"
                                    : "Son toplama: " +
                                      time(dashboard?.health.lastCollection)}
                            </small>
                        </span>
                    </div>
                    <div className="profile">
                        <div className="avatar">
                            {auth.name?.slice(0, 2).toUpperCase()}
                        </div>
                        <div>
                            <strong>{auth.name}</strong>
                            <span>
                                {admin
                                    ? "Sistem yöneticisi"
                                    : "Güvenlik gözlemcisi"}
                            </span>
                        </div>
                        <button
                            title="Çıkış"
                            onClick={async () => {
                                if (
                                    dirty &&
                                    !confirm(
                                        "Kaydedilmemiş değişiklikler var. Çıkış yapılsın mı?",
                                    )
                                )
                                    return;
                                await request("/auth/logout", "POST");
                                location.reload();
                            }}
                        >
                            <LogOut size={17} />
                        </button>
                    </div>
                </div>
            </aside>
            <div className="main">
                <header className="topbar">
                    <button
                        className="mobile-menu"
                        onClick={() => setMobile(!mobile)}
                    >
                        <Menu />
                    </button>
                    <div className="breadcrumb">
                        Çalışma alanı <ChevronRight size={14} />
                        <strong>{current[1]}</strong>
                    </div>
                    <div className="top-actions">
                        <span className="environment">
                            <i className="dot" />
                            {auth.demo ? "DEMO ORTAMI" : "ŞİRKET İÇİ"}
                        </span>
                        <button title="Yenile" onClick={() => void refresh()}>
                            <RefreshCw size={17} />
                        </button>
                        <div className="avatar small">
                            {auth.name?.slice(0, 1)}
                        </div>
                    </div>
                </header>
                <main className="content">
                    {auth.demo && (
                        <div className="demo-banner">
                            <Radio size={16} />
                            Demo verileri gösteriliyor. Graph, mail ve hesap
                            müdahaleleri dış sisteme gönderilmez.
                        </div>
                    )}
                    {dirty && (
                        <div className="draft-banner" role="status">
                            Kaydedilmemiş ayar değişiklikleri var. Otomatik
                            yenileme taslağınızı değiştirmez.
                            <button
                                className="button secondary"
                                onClick={() => {
                                    if (
                                        confirm(
                                            "Kaydedilmemiş değişiklikler silinsin mi?",
                                        )
                                    )
                                        setSettings(savedSettings);
                                }}
                            >
                                Değişiklikleri geri al
                            </button>
                            <button
                                className="button secondary"
                                onClick={async () => {
                                    if (
                                        confirm(
                                            "Taslak silinip sunucudaki son ayarlar yüklensin mi?",
                                        )
                                    ) {
                                        try {
                                            const latest =
                                                await request<Settings>(
                                                    "/api/settings",
                                                );
                                            setSettings(latest);
                                            setSavedSettings(latest);
                                        } catch (e) {
                                            setError((e as Error).message);
                                        }
                                    }
                                }}
                            >
                                Sunucudan yeniden yükle
                            </button>
                        </div>
                    )}
                    {error && (
                        <div className="error toast" role="alert">
                            {error}
                            <button onClick={() => setError("")}>
                                <X size={16} />
                            </button>
                        </div>
                    )}
                    {notice && (
                        <div className="success toast" role="status">
                            <Check size={17} />
                            {notice}
                            <button onClick={() => setNotice("")}>
                                <X size={16} />
                            </button>
                        </div>
                    )}
                    <div className="page-heading">
                        <div>
                            <span className="eyebrow">
                                GÜVENLİK OPERASYONLARI
                            </span>
                            <h1>{current[1]}</h1>
                            <p>
                                {
                                    (
                                        {
                                            overview:
                                                "Kimlik güvenliğinizin nabzını tek bir yerden takip edin.",
                                            incidents:
                                                "Tespitleri inceleyin, önceliklendirin ve müdahaleleri yönetin.",
                                            logs: "Microsoft 365 giriş hareketlerini ve kaynak kayıtlarını araştırın.",
                                            rules: "Tespit eşiklerini, süreleri ve müdahale davranışlarını yapılandırın.",
                                            notifications:
                                                "Doğru olayları, doğru kişilere ve kanallara ulaştırın.",
                                            dependencies:
                                                "Periyodik paket sürümü ve güvenlik kontrolleri.",
                                            deliveries:
                                                "Bekleyen, gönderilen ve başarısız bildirimlerin teslimat geçmişi.",
                                            operations:
                                                "Lisans yenileme hatırlatmaları, yönetici özetleri ve olay sorumluluğu.",
                                            connections:
                                                "Veritabanı, Graph ve mail kanallarını doğrulayın.",
                                            audit: "Yapılandırma değişiklikleri ve müdahaleler için işlem izi.",
                                            system: "Toplama sağlığı, veri saklama ve müdahale güvenliği.",
                                        } as Record<string, string>
                                    )[tab]
                                }
                            </p>
                        </div>
                        {tab === "overview" && (
                            <button
                                className="button secondary"
                                onClick={async () => {
                                    try {
                                        await request("/api/collect", "POST");
                                        setNotice("Toplama isteği alındı.");
                                        setTimeout(refresh, 1500);
                                    } catch (e) {
                                        setError((e as Error).message);
                                    }
                                }}
                                disabled={!admin}
                            >
                                <RefreshCw size={16} />
                                Şimdi kontrol et
                            </button>
                        )}
                        {[
                            "rules",
                            "notifications",
                            "system",
                            "operations",
                            "dependencies",
                        ].includes(tab) &&
                            settings && (
                                <button
                                    className="button primary"
                                    disabled={busy}
                                    onClick={() => void save(settings)}
                                >
                                    <Save size={16} />
                                    {busy
                                        ? "Kaydediliyor…"
                                        : "Değişiklikleri kaydet"}
                                </button>
                            )}
                    </div>
                    {tab === "overview" && (
                        <Overview
                            data={dashboard}
                            settings={settings}
                            open={setSelected}
                            changeTab={setTab}
                        />
                    )}
                    {tab === "incidents" && (
                        <IncidentList open={setSelected} onError={setError} />
                    )}
                    {tab === "logs" && (
                        <Logs onError={setError} scope={auth.scope} />
                    )}
                    {tab === "dependencies" && settings && admin && (
                        <Dependencies
                            settings={settings}
                            update={setSettings}
                            onError={setError}
                        />
                    )}
                    {tab === "deliveries" && admin && (
                        <Deliveries onError={setError} />
                    )}
                    {tab === "operations" && settings && (
                        <Operations
                            settings={settings}
                            update={setSettings}
                            onError={setError}
                        />
                    )}
                    {tab === "connections" && admin && (
                        <ConnectionCenter onError={setError} />
                    )}
                    {tab === "rules" && settings && (
                        <Rules settings={settings} update={setSettings} />
                    )}
                    {tab === "notifications" && settings && (
                        <Routes settings={settings} update={setSettings} />
                    )}
                    {tab === "security" && settings && admin && <SecurityCenter settings={settings} update={setSettings} onError={setError} />}
                    {tab === "audit" && <Audit onError={setError} />}
                    {tab === "system" && settings && (
                        <System
                            settings={settings}
                            update={setSettings}
                            toggleStop={toggleStop}
                            health={dashboard?.health}
                            onError={setError}
                        />
                    )}
                    <footer className="content-footer">
                        <span>
                            <Shield size={13} />
                            SKYART GUARD
                        </span>
                        <span>
                            UTC kayıt · Türkiye saati gösterim · v1.0.0-rc.8
                        </span>
                    </footer>
                </main>
            </div>
            {selected && (
                <IncidentDrawer
                    incident={selected}
                    close={() => setSelected(null)}
                    admin={admin}
                    analyst={admin || auth.roles.includes("Skyart.Analyst")}
                    onError={setError}
                    changed={refresh}
                />
            )}
        </div>
    );
}
function Badge({ severity }: { severity: string }) {
    return (
        <span className={"badge " + severity.toLowerCase()}>
            <i />
            {levels[severity] ?? severity}
        </span>
    );
}
function Empty({ text = "Henüz kayıt yok." }: { text?: string }) {
    return (
        <div className="empty">
            <CheckCircle2 size={32} />
            <strong>{text}</strong>
            <span>Yeni veriler geldiğinde burada görünecek.</span>
        </div>
    );
}
function Overview({
    data,
    settings,
    open,
    changeTab,
}: {
    data: Dashboard | null;
    settings: Settings | null;
    open: (i: Incident) => void;
    changeTab: (s: string) => void;
}) {
    if (!data)
        return (
            <div className="panel">
                <Empty text="Veriler hazırlanıyor" />
            </div>
        );
    const counts = ["Low", "Medium", "High", "Critical"].map(
        (l) => data.incidents.filter((i) => i.severity === l).length,
    );
    const total = Math.max(
        1,
        counts.reduce((a, b) => a + b, 0),
    );
    const cards = [
        {
            title: "Açık güvenlik olayı",
            value: data.open,
            sub: "İnceleme bekleyen ve aktif olaylar",
            icon: ShieldAlert,
            color: "orange",
        },
        {
            title: "Kritik öncelik",
            value: data.critical,
            sub: "Öncelikli değerlendirme gerektirir",
            icon: AlertTriangle,
            color: "red",
        },
        {
            title: "Son giriş kayıtları",
            value: data.recentLogs.length,
            sub: "Son 100 kayıt içindeki görünür girişler",
            icon: Activity,
            color: "blue",
        },
        {
            title: "Aktif tespit kuralı",
            value: settings?.rules.filter((r) => r.enabled).length ?? "—",
            sub: "Hesap, cihaz ve dizin kontrolleri",
            icon: SlidersHorizontal,
            color: "purple",
        },
    ];
    return (
        <>
            <div className="stats">
                {cards.map((c) => (
                    <div className="stat" key={c.title}>
                        <div className="stat-top">
                            <span>{c.title}</span>
                            <div className={"stat-icon " + c.color}>
                                <c.icon size={18} />
                            </div>
                        </div>
                        <strong>{c.value}</strong>
                        <small>{c.sub}</small>
                    </div>
                ))}
            </div>
            <div className="overview-grid">
                <section className="panel activity-panel">
                    <div className="panel-heading">
                        <div>
                            <h2>Giriş hareketleri</h2>
                            <p>
                                Son kayıtlardaki başarılı ve başarısız denemeler
                            </p>
                        </div>
                        <span className="subtle-tag">Son kayıtlar</span>
                    </div>
                    <div className="chart-legend">
                        <span>
                            <i className="legend-dot blue" />
                            Başarısız
                        </span>
                        <span>
                            <i className="legend-dot pale" />
                            Başarılı
                        </span>
                    </div>
                    <ActivityChart logs={data.recentLogs} />
                </section>
                <section className="panel posture">
                    <div className="panel-heading">
                        <div>
                            <h2>Müdahale durumu</h2>
                            <p>Otomasyon güvenlik kontrolü</p>
                        </div>
                        <Shield size={19} />
                    </div>
                    <div
                        className={
                            "posture-icon " +
                            (settings?.emergencyStop ? "safe" : "warn")
                        }
                    >
                        <Shield size={36} />
                    </div>
                    <h3>
                        {settings?.emergencyStop
                            ? "Gözlem altında"
                            : "Müdahale kullanılabilir"}
                    </h3>
                    <p>
                        {settings?.emergencyStop
                            ? "Acil durdurma açık. Kayıt ve tespit devam eder; hesaplara müdahale edilmez."
                            : "Yalnızca etkin kural modları, yetkiler ve güvenlik sınırları kapsamında işlem yapılabilir."}
                    </p>
                    <button
                        className="text-button"
                        onClick={() => changeTab("system")}
                    >
                        Güvenlik ayarları <ArrowUpRight size={15} />
                    </button>
                </section>
            </div>
            <div className="overview-grid bottom">
                <section className="panel">
                    <div className="panel-heading">
                        <div>
                            <h2>
                                Son güvenlik olayları{" "}
                                <span className="count-pill">
                                    {data.incidents.length}
                                </span>
                            </h2>
                            <p>İncelemeyi bekleyen son tespitler</p>
                        </div>
                        <button
                            className="text-button"
                            onClick={() => changeTab("incidents")}
                        >
                            Tüm olaylar <ChevronRight size={15} />
                        </button>
                    </div>
                    <IncidentTable
                        items={data.incidents.slice(0, 5)}
                        open={open}
                    />
                </section>
                <section className="panel">
                    <div className="panel-heading">
                        <div>
                            <h2>Öncelik dağılımı</h2>
                            <p>Son 100 görünür olay</p>
                        </div>
                    </div>
                    <div className="distribution">
                        {["Critical", "High", "Medium", "Low"].map((l, i) => (
                            <div className="dist-row" key={l}>
                                <div>
                                    <Badge severity={l} />
                                    <strong>{counts[3 - i]}</strong>
                                </div>
                                <div className="track">
                                    <div
                                        className={l.toLowerCase()}
                                        style={{
                                            width: `${(counts[3 - i] / total) * 100}%`,
                                        }}
                                    />
                                </div>
                            </div>
                        ))}
                    </div>
                    <div className="health-line">
                        <i
                            className={
                                data.health.lastError ? "dot amber" : "dot"
                            }
                        />
                        {data.health.lastError
                            ? "Kaynak bağlantısını kontrol edin"
                            : "Toplama servisi izleniyor"}
                        <small>{time(data.health.lastCollection)}</small>
                    </div>
                </section>
            </div>
        </>
    );
}
function ActivityChart({ logs }: { logs: Log[] }) {
    const sorted = [...logs].sort((a, b) =>
        a.occurredAt.localeCompare(b.occurredAt),
    );
    const start = sorted.length
        ? new Date(sorted[0].occurredAt).getTime()
        : Date.now() - 3600000;
    const end = Date.now();
    const buckets = Array.from({ length: 24 }, () => ({ ok: 0, fail: 0 }));
    logs.forEach((l) => {
        const i = Math.min(
            23,
            Math.max(
                0,
                Math.floor(
                    ((new Date(l.occurredAt).getTime() - start) /
                        Math.max(1, end - start)) *
                        24,
                ),
            ),
        );
        if (l.errorCode === 0) buckets[i].ok++;
        else buckets[i].fail++;
    });
    const max = Math.max(1, ...buckets.map((b) => b.ok + b.fail));
    return (
        <div className="chart">
            <div className="chart-y">
                {[max, Math.round(max * 0.66), Math.round(max * 0.33), 0].map(
                    (n, i) => (
                        <span key={i}>{n}</span>
                    ),
                )}
            </div>
            <div className="plot">
                <div className="gridlines">
                    <i />
                    <i />
                    <i />
                    <i />
                </div>
                <div className="bars">
                    {buckets.map((b, i) => (
                        <div
                            className="bar-group"
                            key={i}
                            title={`${b.fail} başarısız / ${b.ok} başarılı`}
                        >
                            <div
                                className="bar fail"
                                style={{ height: `${(b.fail / max) * 100}%` }}
                            />
                            <div
                                className="bar ok"
                                style={{ height: `${(b.ok / max) * 100}%` }}
                            />
                        </div>
                    ))}
                </div>
                <div className="chart-x">
                    <span>
                        {new Date(start).toLocaleTimeString("tr-TR", {
                            timeZone: "Europe/Istanbul",
                            hour: "2-digit",
                            minute: "2-digit",
                        })}
                    </span>
                    <span>Giriş kayıtları</span>
                    <span>Şimdi</span>
                </div>
            </div>
        </div>
    );
}
function IncidentTable({
    items,
    open,
}: {
    items: Incident[];
    open: (i: Incident) => void;
}) {
    return items.length ? (
        <div className="table-scroll">
            <table>
                <thead>
                    <tr>
                        <th>OLAY / HESAP</th>
                        <th>ÖNCELİK</th>
                        <th>DURUM</th>
                        <th>SON GÖRÜLME</th>
                        <th />
                    </tr>
                </thead>
                <tbody>
                    {items.map((i) => (
                        <tr
                            key={i.id}
                            onClick={() => open(i)}
                            tabIndex={0}
                            onKeyDown={(e) => e.key === "Enter" && open(i)}
                        >
                            <td>
                                <div className="event-cell">
                                    <div
                                        className={
                                            "event-icon " +
                                            i.severity.toLowerCase()
                                        }
                                    >
                                        <ShieldAlert size={17} />
                                    </div>
                                    <div>
                                        <strong>{i.ruleName}</strong>
                                        <small>
                                            {i.subject === "tenant"
                                                ? "Şirket geneli"
                                                : i.subject.length > 28
                                                  ? i.subject.slice(0, 28) + "…"
                                                  : i.subject}
                                        </small>
                                    </div>
                                </div>
                            </td>
                            <td>
                                <Badge severity={i.severity} />
                            </td>
                            <td>
                                <span className={"status " + i.status}>
                                    {statuses[i.status]}
                                </span>
                            </td>
                            <td className="date">{time(i.lastSeen)}</td>
                            <td>
                                <ChevronRight size={16} />
                            </td>
                        </tr>
                    ))}
                </tbody>
            </table>
        </div>
    ) : (
        <Empty text="Güvenlik olayı bulunmuyor" />
    );
}
function IncidentList({
    open,
    onError,
}: {
    open: (i: Incident) => void;
    onError: (s: string) => void;
}) {
    const [data, setData] = useState<Page<Incident> | null>(null),
        [page, setPage] = useState(1),
        [status, setStatus] = useState("");
    useEffect(() => {
        request<Page<Incident>>(
            `/api/incidents?page=${page}&size=20${status ? "&status=" + status : ""}`,
        )
            .then(setData)
            .catch((e) => onError(e.message));
    }, [page, status]);
    return (
        <section className="panel">
            <div className="toolbar">
                <div className="filter-label">
                    <ShieldAlert size={18} />
                    Olay kayıtları
                </div>
                <select
                    aria-label="Olay durumu"
                    value={status}
                    onChange={(e) => {
                        setPage(1);
                        setStatus(e.target.value);
                    }}
                >
                    <option value="">Tüm durumlar</option>
                    {Object.entries(statuses).map(([k, v]) => (
                        <option key={k} value={k}>
                            {v}
                        </option>
                    ))}
                </select>
            </div>
            <IncidentTable items={data?.items ?? []} open={open} />
            <Pagination
                page={page}
                count={data?.items.length ?? 0}
                total={data?.total ?? 0}
                set={setPage}
            />
        </section>
    );
}
function Pagination({
    page,
    count,
    total,
    set,
}: {
    page: number;
    count: number;
    total: number;
    set: (n: number) => void;
}) {
    return (
        <div className="pagination">
            <span>
                {total >= 0 ? `${total} kayıt · ` : ""}Sayfa {page}
            </span>
            <div>
                <button
                    className="button secondary"
                    disabled={page === 1}
                    onClick={() => set(page - 1)}
                >
                    Önceki
                </button>
                <button
                    className="button secondary"
                    disabled={count < 20}
                    onClick={() => set(page + 1)}
                >
                    Sonraki
                </button>
            </div>
        </div>
    );
}
function Logs({
    onError,
    scope,
}: {
    onError: (s: string) => void;
    scope?: string[];
}) {
    const [data, setData] = useState<Page<Log> | null>(null),
        [page, setPage] = useState(1),
        [query, setQuery] = useState(scope?.[0] ?? ""),
        [user, setUser] = useState(scope?.[0] ?? "");
    useEffect(() => {
        request<Page<Log>>(
            `/api/logs?page=${page}&size=20&user=${encodeURIComponent(user)}`,
        )
            .then(setData)
            .catch((e) => onError(e.message));
    }, [page, user]);
    return (
        <section className="panel">
            <form
                className="toolbar"
                onSubmit={(e) => {
                    e.preventDefault();
                    setPage(1);
                    setUser(query);
                }}
            >
                <div className="search">
                    <Search size={17} />
                    <input
                        placeholder="Kullanıcı adresi veya nesne kimliği ara"
                        value={query}
                        onChange={(e) => setQuery(e.target.value)}
                    />
                </div>
                <button className="button secondary">Ara</button>
            </form>
            {data?.items.length ? (
                <div className="table-scroll">
                    <table>
                        <thead>
                            <tr>
                                <th>KULLANICI</th>
                                <th>SONUÇ</th>
                                <th>KAYNAK IP</th>
                                <th>UYGULAMA / CİHAZ</th>
                                <th>ZAMAN</th>
                            </tr>
                        </thead>
                        <tbody>
                            {data.items.map((l) => (
                                <tr key={l.id}>
                                    <td>
                                        <strong>
                                            {l.userName ?? "Bilinmeyen hesap"}
                                        </strong>
                                        <small>
                                            {l.userId ?? "Kimlik yok"}
                                        </small>
                                    </td>
                                    <td>
                                        <span
                                            className={
                                                "status " +
                                                (l.errorCode === 0
                                                    ? "Resolved"
                                                    : "Open")
                                            }
                                        >
                                            {l.category !== "signIn"
                                                ? l.category
                                                : l.errorCode === 0
                                                  ? "Başarılı"
                                                  : l.errorCode}
                                        </span>
                                    </td>
                                    <td>
                                        {l.ip ?? "—"}
                                        <small>{l.country}</small>
                                    </td>
                                    <td>
                                        {l.application ?? l.detail ?? "—"}
                                        <small>
                                            {l.deviceName ??
                                                l.deviceId ??
                                                "Cihaz kimliği yok"}
                                        </small>
                                    </td>
                                    <td className="date">
                                        {time(l.occurredAt)}
                                    </td>
                                </tr>
                            ))}
                        </tbody>
                    </table>
                </div>
            ) : (
                <Empty text="Eşleşen giriş kaydı yok" />
            )}
            <Pagination
                page={page}
                count={data?.items.length ?? 0}
                total={data?.total ?? 0}
                set={setPage}
            />
        </section>
    );
}
function NumberField({
    label,
    value,
    onChange,
    min = 1,
    max = 100000,
}: {
    label: string;
    value: number;
    onChange: (n: number) => void;
    min?: number;
    max?: number;
}) {
    return (
        <label className="field">
            <span>{label}</span>
            <input
                type="number"
                min={min}
                max={max}
                value={value}
                onChange={(e) => onChange(Number(e.target.value))}
            />
        </label>
    );
}
function Rules({
    settings,
    update,
}: {
    settings: Settings;
    update: (s: Settings) => void;
}) {
    function patch(id: string, p: Partial<Rule>) {
        update({
            ...settings,
            rules: settings.rules.map((r) =>
                r.id === id ? { ...r, ...p } : r,
            ),
        });
    }
    return (
        <>
            <div className="info-strip">
                <Shield size={18} />
                <span>
                    Eşikler “büyük veya eşit” olarak uygulanır. Başarısız
                    denemeler tek başına otomatik hesap kapatma yetkisi vermez.
                </span>
            </div>
            <div className="rule-grid">
                {settings.rules.map((r) => (
                    <section className="panel rule-card" key={r.id}>
                        <div className="rule-head">
                            <div className="rule-symbol">
                                <SlidersHorizontal size={20} />
                            </div>
                            <div>
                                <h2>{r.name}</h2>
                                <small>{kinds[r.kind]}</small>
                            </div>
                            <Toggle
                                checked={r.enabled}
                                change={(v) => patch(r.id, { enabled: v })}
                                label={r.name + " etkin"}
                            />
                        </div>
                        <div className="form-grid">
                            <NumberField
                                label="Zaman aralığı (dakika)"
                                value={r.windowMinutes}
                                max={10080}
                                onChange={(v) =>
                                    patch(r.id, { windowMinutes: v })
                                }
                            />
                            <NumberField
                                label="Alarm eşiği"
                                value={r.threshold}
                                onChange={(v) => patch(r.id, { threshold: v })}
                            />
                            <NumberField
                                label="Tekrar bildirimi (dakika)"
                                value={r.cooldownMinutes}
                                max={1440}
                                onChange={(v) =>
                                    patch(r.id, { cooldownMinutes: v })
                                }
                            />
                            <label className="field">
                                <span>Önem seviyesi</span>
                                <select
                                    value={r.severity}
                                    onChange={(e) =>
                                        patch(r.id, {
                                            severity: e.target.value,
                                        })
                                    }
                                >
                                    {Object.entries(levels).map(([k, v]) => (
                                        <option key={k} value={k}>
                                            {v}
                                        </option>
                                    ))}
                                </select>
                            </label>
                            <label className="field">
                                <span>Müdahale modu</span>
                                <select
                                    value={r.mode}
                                    onChange={(e) =>
                                        patch(r.id, { mode: e.target.value })
                                    }
                                >
                                    <option value="Observe">Gözlem</option>
                                    <option value="Approval">
                                        Yetkili onayı
                                    </option>
                                    <option value="Automatic">
                                        Otomatik (güvenlik koşullu)
                                    </option>
                                </select>
                            </label>
                            <label className="field">
                                <span>Müdahale işlemi</span>
                                <select
                                    value={r.action}
                                    onChange={(e) =>
                                        patch(r.id, { action: e.target.value })
                                    }
                                >
                                    <option value="RevokeSessions">
                                        Oturumları iptal et
                                    </option>
                                    <option value="DisableAccount">
                                        Hesabı kapat + oturum iptali
                                    </option>
                                </select>
                            </label>
                        </div>
                        <label className="field">
                            <span>Kural adı</span>
                            <input
                                value={r.name}
                                onChange={(e) =>
                                    patch(r.id, { name: e.target.value })
                                }
                            />
                        </label>
                        <label className="field">
                            <span>
                                Yalnızca bu hesap kimlikleri (boş: tüm hesaplar)
                            </span>
                            <input
                                value={(r.includedUserIds ?? []).join(", ")}
                                onChange={(e) =>
                                    patch(r.id, {
                                        includedUserIds: e.target.value
                                            .split(",")
                                            .map((x) => x.trim())
                                            .filter(Boolean),
                                    })
                                }
                            />
                        </label>
                        <label className="field">
                            <span>Hariç hesap kimlikleri (virgülle)</span>
                            <input
                                value={r.excludedUserIds.join(", ")}
                                onChange={(e) =>
                                    patch(r.id, {
                                        excludedUserIds: e.target.value
                                            .split(",")
                                            .map((x) => x.trim())
                                            .filter(Boolean),
                                    })
                                }
                            />
                        </label>
                        <div className="toolbar">
                            <button
                                className="text-button"
                                onClick={() =>
                                    update({
                                        ...settings,
                                        rules: [
                                            ...settings.rules,
                                            {
                                                ...r,
                                                id: crypto.randomUUID(),
                                                name: r.name + " · Özel",
                                            },
                                        ],
                                    })
                                }
                            >
                                <Plus size={14} />
                                Özel kapsam için kopyala
                            </button>
                            <button
                                className="icon-danger"
                                aria-label={r.name + " sil"}
                                onClick={() =>
                                    update({
                                        ...settings,
                                        rules: settings.rules.filter(
                                            (x) => x.id !== r.id,
                                        ),
                                    })
                                }
                            >
                                <Trash2 size={15} />
                            </button>
                        </div>
                        <div className="rule-foot">
                            <Badge severity={r.severity} />
                            <span>
                                {r.mode === "Observe"
                                    ? "Yalnızca tespit ve bildirim"
                                    : r.mode === "Approval"
                                      ? "Yönetici onayı gerekli"
                                      : "Yüksek güven sinyali + işlem sınırı"}
                            </span>
                        </div>
                    </section>
                ))}
            </div>
        </>
    );
}
function Toggle({
    checked,
    change,
    label,
}: {
    checked: boolean;
    change: (b: boolean) => void;
    label: string;
}) {
    return (
        <button
            type="button"
            role="switch"
            aria-checked={checked}
            aria-label={label}
            className={"toggle " + (checked ? "on" : "")}
            onClick={() => change(!checked)}
        >
            <span />
        </button>
    );
}
function Routes({
    settings,
    update,
}: {
    settings: Settings;
    update: (s: Settings) => void;
}) {
    function patch(id: string, p: Partial<Route>) {
        update({
            ...settings,
            routes: settings.routes.map((r) =>
                r.id === id ? { ...r, ...p } : r,
            ),
        });
    }
    return (
        <>
            <div className="info-strip">
                <Mail size={18} />
                <span>
                    Boş hesap ve olay kapsamı tümünü içerir. Kapsamlı alıcılar,
                    yalnızca olayın bütün hesaplarını görmeye yetkiliyse
                    bildirim alır. Harici yedek kanal ayrıntı içermez.
                </span>
            </div>
            <button
                className="button secondary add-button"
                onClick={() =>
                    update({
                        ...settings,
                        routes: [
                            ...settings.routes,
                            {
                                id: crypto.randomUUID(),
                                name: "Yeni bildirim kuralı",
                                enabled: true,
                                recipients: [],
                                userIds: [],
                                kinds: [],
                                minimumSeverity: "High",
                                backup: false,
                                includeDetails: false,
                            },
                        ],
                    })
                }
            >
                <Plus size={17} />
                Alıcı kuralı ekle
            </button>
            <div className="rule-grid">
                {settings.routes.map((r) => (
                    <section className="panel rule-card" key={r.id}>
                        <div className="rule-head">
                            <div className="rule-symbol">
                                <Bell size={20} />
                            </div>
                            <input
                                className="title-input"
                                aria-label="Bildirim kuralı adı"
                                value={r.name}
                                onChange={(e) =>
                                    patch(r.id, { name: e.target.value })
                                }
                            />
                            <Toggle
                                checked={r.enabled}
                                change={(v) => patch(r.id, { enabled: v })}
                                label="Bildirim etkin"
                            />
                            <button
                                className="icon-danger"
                                title="Kuralı sil"
                                onClick={() =>
                                    update({
                                        ...settings,
                                        routes: settings.routes.filter(
                                            (x) => x.id !== r.id,
                                        ),
                                    })
                                }
                            >
                                <Trash2 size={17} />
                            </button>
                        </div>
                        <label className="field">
                            <span>Alıcı adresleri (virgülle)</span>
                            <input
                                placeholder="it@firma.com"
                                value={r.recipients.join(", ")}
                                onChange={(e) =>
                                    patch(r.id, {
                                        recipients: e.target.value
                                            .split(",")
                                            .map((x) => x.trim())
                                            .filter(Boolean),
                                    })
                                }
                            />
                        </label>
                        <label className="field">
                            <span>
                                İzlenecek kullanıcı nesne kimlikleri (boş: tüm
                                hesaplar)
                            </span>
                            <textarea
                                value={r.userIds.join(", ")}
                                onChange={(e) =>
                                    patch(r.id, {
                                        userIds: e.target.value
                                            .split(",")
                                            .map((x) => x.trim())
                                            .filter(Boolean),
                                    })
                                }
                            />
                        </label>
                        <label className="field">
                            <span>En düşük önem seviyesi</span>
                            <select
                                value={r.minimumSeverity}
                                onChange={(e) =>
                                    patch(r.id, {
                                        minimumSeverity: e.target.value,
                                    })
                                }
                            >
                                {Object.entries(levels).map(([k, v]) => (
                                    <option key={k} value={k}>
                                        {v}
                                    </option>
                                ))}
                            </select>
                        </label>
                        <div className="kind-options">
                            {Object.entries(kinds).map(([k, v]) => (
                                <label key={k}>
                                    <input
                                        type="checkbox"
                                        checked={r.kinds.includes(k)}
                                        onChange={(e) =>
                                            patch(r.id, {
                                                kinds: e.target.checked
                                                    ? [...r.kinds, k]
                                                    : r.kinds.filter(
                                                          (x) => x !== k,
                                                      ),
                                            })
                                        }
                                    />
                                    {v}
                                </label>
                            ))}
                        </div>
                        <label className="check-field">
                            <input
                                type="checkbox"
                                checked={r.backup}
                                onChange={(e) =>
                                    patch(r.id, { backup: e.target.checked })
                                }
                            />
                            Bağımsız SMTP yedek kanalından gönder
                        </label>
                        <label className="check-field">
                            <input
                                type="checkbox"
                                disabled={r.backup}
                                checked={r.includeDetails && !r.backup}
                                onChange={(e) =>
                                    patch(r.id, {
                                        includeDetails: e.target.checked,
                                    })
                                }
                            />
                            Teknik olay özetini dahil et
                        </label>
                    </section>
                ))}
            </div>
            {!settings.routes.length && (
                <section className="panel">
                    <Empty text="Henüz bildirim alıcısı tanımlanmadı" />
                </section>
            )}
        </>
    );
}
function Audit({ onError }: { onError: (s: string) => void }) {
    const [rows, setRows] = useState<
        {
            id: string;
            at: string;
            actor: string;
            operation: string;
            target: string;
            detail: string;
        }[]
    >([]);
    useEffect(() => {
        request<typeof rows>("/api/audit")
            .then(setRows)
            .catch((e) => onError(e.message));
    }, []);
    return (
        <section className="panel">
            <div className="panel-heading">
                <div>
                    <h2>İşlem geçmişi</h2>
                    <p>Son 200 işlem · Gizli bilgiler kaydedilmez</p>
                </div>
                <ScrollText size={20} />
            </div>
            {rows.length ? (
                <div className="table-scroll">
                    <table>
                        <thead>
                            <tr>
                                <th>İŞLEM</th>
                                <th>AKTÖR</th>
                                <th>AÇIKLAMA</th>
                                <th>ZAMAN</th>
                            </tr>
                        </thead>
                        <tbody>
                            {rows.map((r) => (
                                <tr key={r.id}>
                                    <td>
                                        <strong>{r.operation}</strong>
                                        <small>{r.target}</small>
                                    </td>
                                    <td>{r.actor}</td>
                                    <td>{r.detail}</td>
                                    <td className="date">{time(r.at)}</td>
                                </tr>
                            ))}
                        </tbody>
                    </table>
                </div>
            ) : (
                <Empty />
            )}
        </section>
    );
}
function System({
    settings,
    update,
    toggleStop,
    health,
    onError,
}: {
    settings: Settings;
    update: (s: Settings) => void;
    toggleStop: () => void;
    health?: Dashboard["health"];
    onError: (s: string) => void;
}) {
    const [system, setSystem] = useState<Record<string, unknown>>({}),
        [actions, setActions] = useState<
            {
                id: string;
                userId: string;
                action: string;
                status: string;
                at: string;
                reason: string;
            }[]
        >([]);
    useEffect(() => {
        request<Record<string, unknown>>("/api/system")
            .then(setSystem)
            .catch((e) => onError(e.message));
        request<typeof actions>("/api/actions")
            .then(setActions)
            .catch((e) => onError(e.message));
    }, []);
    const patch = (p: Partial<Settings>) => update({ ...settings, ...p });
    return (
        <>
            <section
                className={
                    "emergency " +
                    (settings.emergencyStop ? "stopped" : "enabled")
                }
            >
                <div>
                    <PauseCircle size={28} />
                    <div>
                        <h2>
                            {settings.emergencyStop
                                ? "Acil durdurma açık"
                                : "Müdahale kapısı açık"}
                        </h2>
                        <p>
                            Log toplama ve tespit her iki durumda da devam eder.
                            Bu ayar tüm hesap müdahalelerini sınırlar.
                        </p>
                    </div>
                </div>
                <button className="button secondary" onClick={toggleStop}>
                    {settings.emergencyStop
                        ? "Müdahaleleri etkinleştir"
                        : "Müdahaleleri durdur"}
                </button>
            </section>
            <div className="rule-grid">
                <section className="panel rule-card">
                    <h2>Toplama ve saklama</h2>
                    <div className="form-grid">
                        <NumberField
                            label="Toplama sıklığı (saniye)"
                            min={10}
                            max={3600}
                            value={settings.pollSeconds}
                            onChange={(v) => patch({ pollSeconds: v })}
                        />
                        <NumberField
                            label="Örtüşme (dakika)"
                            value={settings.overlapMinutes}
                            max={1440}
                            onChange={(v) => patch({ overlapMinutes: v })}
                        />
                        <NumberField
                            label="En uzun dilim (dakika)"
                            value={settings.maxBatchMinutes}
                            max={1440}
                            onChange={(v) => patch({ maxBatchMinutes: v })}
                        />
                        <NumberField
                            label="İlk tarama (dakika)"
                            value={settings.initialLookbackMinutes}
                            max={10080}
                            onChange={(v) =>
                                patch({ initialLookbackMinutes: v })
                            }
                        />
                        <NumberField
                            label="Ham kayıt saklama (gün)"
                            min={7}
                            max={730}
                            value={settings.rawRetentionDays}
                            onChange={(v) => patch({ rawRetentionDays: v })}
                        />
                        <NumberField
                            label="Olay saklama (gün)"
                            min={7}
                            max={3650}
                            value={settings.incidentRetentionDays}
                            onChange={(v) =>
                                patch({ incidentRetentionDays: v })
                            }
                        />
                        <NumberField
                            label="Cihaz geçmişi (gün)"
                            max={90}
                            value={settings.deviceBaselineDays}
                            onChange={(v) => patch({ deviceBaselineDays: v })}
                        />
                        <NumberField
                            label="Kesinti alarmı (dakika)"
                            min={2}
                            value={settings.staleAfterMinutes}
                            onChange={(v) => patch({ staleAfterMinutes: v })}
                        />
                    </div>
                </section>
                <section className="panel rule-card">
                    <h2>Müdahale sınırları</h2>
                    <p className="muted">
                        Gözlem modu ve acil durdurma varsayılan olarak açıktır.
                        Otomatik müdahaleler yalnızca yüksek güvenli sinyaller
                        için çalışır.
                    </p>
                    <NumberField
                        label="Saatlik en fazla müdahale"
                        max={20}
                        value={settings.maxActionsPerHour}
                        onChange={(v) => patch({ maxActionsPerHour: v })}
                    />
                    <label className="field">
                        <span>Korunan hesap nesne kimlikleri (virgülle)</span>
                        <textarea
                            value={settings.protectedUserIds.join(", ")}
                            onChange={(e) =>
                                patch({
                                    protectedUserIds: e.target.value
                                        .split(",")
                                        .map((x) => x.trim())
                                        .filter(Boolean),
                                })
                            }
                        />
                    </label>
                    <div className="integration-list">
                        {[
                            ["Veri kaynağı", health?.source],
                            [
                                "Son başarılı toplama",
                                time(health?.lastCollection),
                            ],
                            ["Son analiz", time(health?.lastDetection)],
                            [
                                "Graph müdahale kimliği",
                                system.responseConfigured
                                    ? "Tanımlı"
                                    : "Tanımlanmadı",
                            ],
                            [
                                "Ana mail kanalı",
                                system.mailConfigured
                                    ? "Tanımlı"
                                    : "Tanımlanmadı",
                            ],
                            [
                                "Bağımsız yedek kanal",
                                health?.backupConfigured
                                    ? "Tanımlı"
                                    : "Tanımlanmadı",
                            ],
                            [
                                "Dizin denetimi",
                                system.directoryAuditEnabled
                                    ? "Açık"
                                    : "Kapalı",
                            ],
                            [
                                "Gelen kutusu kuralları",
                                system.inboxRulesEnabled ? "Açık" : "Kapalı",
                            ],
                        ].map(([k, v]) => (
                            <div key={k}>
                                <span>{k}</span>
                                <strong>{String(v ?? "—")}</strong>
                            </div>
                        ))}
                    </div>
                </section>
            </div>
            <section className="panel">
                <div className="panel-heading">
                    <div>
                        <h2>Müdahale geçmişi</h2>
                        <p>
                            Belirsiz sonuçlar otomatik tekrarlanmaz; Entra'da
                            kontrol edilmelidir.
                        </p>
                    </div>
                </div>
                {actions.length ? (
                    <div className="table-scroll">
                        <table>
                            <thead>
                                <tr>
                                    <th>HESAP</th>
                                    <th>İŞLEM</th>
                                    <th>SONUÇ</th>
                                    <th>ZAMAN</th>
                                </tr>
                            </thead>
                            <tbody>
                                {actions.map((a) => (
                                    <tr key={a.id}>
                                        <td>{a.userId}</td>
                                        <td>{a.action}</td>
                                        <td>
                                            {a.status}
                                            <small>{a.reason}</small>
                                        </td>
                                        <td>{time(a.at)}</td>
                                    </tr>
                                ))}
                            </tbody>
                        </table>
                    </div>
                ) : (
                    <Empty text="Henüz hesap müdahalesi yapılmadı" />
                )}
            </section>
        </>
    );
}
function IncidentDrawer({
    incident,
    close,
    admin,
    analyst,
    onError,
    changed,
}: {
    incident: Incident;
    close: () => void;
    admin: boolean;
    analyst: boolean;
    onError: (s: string) => void;
    changed: () => void;
}) {
    const [i, setI] = useState(incident),
        [assignee, setAssignee] = useState(incident.assignee ?? ""),
        [due, setDue] = useState(
            incident.dueAt
                ? new Intl.DateTimeFormat("sv-SE", {
                      timeZone: "Europe/Istanbul",
                      year: "numeric",
                      month: "2-digit",
                      day: "2-digit",
                      hour: "2-digit",
                      minute: "2-digit",
                  })
                      .format(new Date(incident.dueAt))
                      .replace(" ", "T")
                : "",
        ),
        [note, setNote] = useState(incident.note ?? ""),
        [status, setStatus] = useState(incident.status),
        [logs, setLogs] = useState<Log[]>([]),
        [pending, setPending] = useState(false);
    useEffect(() => {
        if (i.userIds[0])
            request<Page<Log>>(
                "/api/logs?size=100&user=" + encodeURIComponent(i.userIds[0]),
            )
                .then((p) => setLogs(p.items))
                .catch(() => {});
    }, [i.id]);
    async function save() {
        try {
            await request("/api/incidents/" + i.id, "PUT", { status, note });
            setI({ ...i, status, note });
            changed();
        } catch (e) {
            onError((e as Error).message);
        }
    }
    async function assign() {
        try {
            await request(`/api/incidents/${i.id}/assignment`, "PUT", {
                assignee: assignee.trim() || null,
                dueAt: due ? new Date(due + ":00+03:00").toISOString() : null,
            });
            setI(await request<Incident>(`/api/incidents/${i.id}`));
            changed();
        } catch (e) {
            onError((e as Error).message);
        }
    }
    async function respond(user: string) {
        if (
            !confirm(
                "Bu hesap için kuralda seçili müdahaleyi uygulamak istediğinizden emin misiniz? Erişim etkilenebilir.",
            )
        )
            return;
        setPending(true);
        try {
            await request("/api/incidents/" + i.id + "/respond", "POST", {
                userId: user,
            });
            changed();
            alert(
                "İşlem Graph tarafından kabul edildi. Etki uygulamaya göre gecikebilir.",
            );
        } catch (e) {
            onError((e as Error).message);
        } finally {
            setPending(false);
        }
    }
    return (
        <div className="drawer-overlay" onClick={close}>
            <aside
                className="drawer"
                onClick={(e) => e.stopPropagation()}
                role="dialog"
                aria-modal="true"
                aria-label="Olay detayı"
            >
                <div className="drawer-top">
                    <span className="eyebrow">GÜVENLİK OLAYI</span>
                    <button aria-label="Kapat" onClick={close}>
                        <X />
                    </button>
                </div>
                <Badge severity={i.severity} />
                <h2>{i.ruleName}</h2>
                <p>{i.summary}</p>
                <div className="detail-grid">
                    <div>
                        <span>Olay kimliği</span>
                        <code>{i.id}</code>
                    </div>
                    <div>
                        <span>İlk / son görülme</span>
                        <strong>
                            {time(i.firstSeen)}
                            <br />
                            {time(i.lastSeen)}
                        </strong>
                    </div>
                    <div>
                        <span>Sorumlu / son tarih</span>
                        <strong>
                            {i.assignee || "Atanmamış"}
                            <br />
                            {i.dueAt ? time(i.dueAt) : "Son tarih yok"}
                        </strong>
                    </div>
                    <div>
                        <span>Kanıt kaydı</span>
                        <strong>{i.count}</strong>
                    </div>
                    <div>
                        <span>Yüksek güven sinyali</span>
                        <strong>{i.highConfidence ? "Var" : "Yok"}</strong>
                    </div>
                </div>
                {analyst && (
                    <section className="drawer-section">
                        <h3>Sorumlu ve son tarih</h3>
                        <label>
                            Sorumlu e-posta adresi
                            <input
                                type="email"
                                value={assignee}
                                onChange={(e) => setAssignee(e.target.value)}
                            />
                        </label>
                        <label>
                            Son tarih (Türkiye saati)
                            <input
                                type="datetime-local"
                                value={due}
                                onChange={(e) => setDue(e.target.value)}
                            />
                        </label>
                        <button
                            className="button"
                            onClick={() => void assign()}
                        >
                            Atamayı kaydet
                        </button>
                        {i.dueAt && (
                            <p>
                                {new Date(i.dueAt).getTime() < Date.now() &&
                                ["Open", "Investigating"].includes(i.status)
                                    ? "Süre aşıldı · "
                                    : "Son tarih · "}
                                {time(i.dueAt)}
                            </p>
                        )}
                        <h3>İnceleme</h3>
                        <select
                            aria-label="Olay durumu"
                            value={status}
                            onChange={(e) => setStatus(e.target.value)}
                        >
                            {Object.entries(statuses).map(([k, v]) => (
                                <option key={k} value={k}>
                                    {v}
                                </option>
                            ))}
                        </select>
                        <textarea
                            aria-label="İnceleme notu"
                            placeholder="İnceleme notu…"
                            maxLength={2000}
                            value={note}
                            onChange={(e) => setNote(e.target.value)}
                        />
                        <button className="button primary" onClick={save}>
                            <Save size={15} />
                            Durumu kaydet
                        </button>
                    </section>
                )}
                <section className="drawer-section">
                    <h3>Hesaplar</h3>
                    {i.userIds.length ? (
                        i.userIds.map((u) => (
                            <div className="account-row" key={u}>
                                <code>{u}</code>
                                {admin && (
                                    <button
                                        className="button danger"
                                        disabled={pending}
                                        onClick={() => void respond(u)}
                                    >
                                        Müdahale et
                                    </button>
                                )}
                            </div>
                        ))
                    ) : (
                        <p>Bu olay belirli bir hesaba bağlı değil.</p>
                    )}
                    <small>
                        Müdahale kural modu, acil durdurma, korunan hesaplar ve
                        saatlik sınırla denetlenir.
                    </small>
                </section>
                <section className="drawer-section">
                    <h3>Hesap zaman çizelgesi</h3>
                    {logs.slice(0, 20).map((l) => (
                        <div className="timeline-item" key={l.id}>
                            <i
                                className={
                                    l.errorCode === 0 ? "dot" : "dot amber"
                                }
                            />
                            <div>
                                <strong>
                                    {l.category === "signIn"
                                        ? l.errorCode === 0
                                            ? "Başarılı giriş"
                                            : `Başarısız giriş · ${l.errorCode}`
                                        : (l.detail ?? l.category)}
                                </strong>
                                <p>
                                    {l.ip ?? "IP yok"} ·{" "}
                                    {l.application ?? "Uygulama yok"}
                                </p>
                                <small>{time(l.occurredAt)}</small>
                            </div>
                        </div>
                    ))}
                    {!logs.length && <p>Gösterilecek hesap kaydı yok.</p>}
                </section>
            </aside>
        </div>
    );
}
createRoot(document.getElementById("root")!).render(
    <React.StrictMode>
        <App />
    </React.StrictMode>,
);
