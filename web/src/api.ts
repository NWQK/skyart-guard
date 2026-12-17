export type Incident = {
    id: string;
    ruleId: string;
    ruleName: string;
    kind: string;
    severity: string;
    status: string;
    subject: string;
    userIds: string[];
    count: number;
    summary: string;
    evidenceIds: string[];
    firstSeen: string;
    lastSeen: string;
    updatedAt: string;
    highConfidence: boolean;
    note?: string;
    assignee?: string;
    dueAt?: string;
    assignedAt?: string;
};
export type Log = {
    id: string;
    userId?: string;
    userName?: string;
    occurredAt: string;
    errorCode: number;
    ip?: string;
    deviceId?: string;
    deviceName?: string;
    application?: string;
    category: string;
    country?: string;
    detail?: string;
    risk?: string;
};
export type Rule = {
    id: string;
    name: string;
    kind: string;
    enabled: boolean;
    windowMinutes: number;
    threshold: number;
    cooldownMinutes: number;
    severity: string;
    mode: string;
    action: string;
    includedUserIds?: string[];
    excludedUserIds: string[];
};
export type Route = {
    id: string;
    name: string;
    enabled: boolean;
    recipients: string[];
    userIds: string[];
    kinds: string[];
    minimumSeverity: string;
    backup: boolean;
    includeDetails: boolean;
};
export type LicenseSchedule = {
    id: string;
    name: string;
    enabled: boolean;
    renewalDay: number;
    recipients: string[];
    backup: boolean;
};
export type DigestSchedule = {
    id: string;
    name: string;
    enabled: boolean;
    weekly: boolean;
    weekday: string;
    hour: number;
    recipients: string[];
    userIds: string[];
    kinds: string[];
    backup: boolean;
};
export type Settings = {
    panelLoginRecipients: string[];
    updateChecksEnabled: boolean;
    updateCheckHours: number;
    licenseMonitoringEnabled: boolean;
    licenses: LicenseSchedule[];
    digests: DigestSchedule[];
    escalationRecipients: string[];
    escalationBackup: boolean;
    version: number;
    pollSeconds: number;
    overlapMinutes: number;
    maxBatchMinutes: number;
    initialLookbackMinutes: number;
    rawRetentionDays: number;
    incidentRetentionDays: number;
    deviceBaselineDays: number;
    staleAfterMinutes: number;
    emergencyStop: boolean;
    maxActionsPerHour: number;
    protectedUserIds: string[];
    rules: Rule[];
    routes: Route[];
};
export type Health = {
    lastCollection?: string;
    lastDetection?: string;
    lastError?: string;
    source: string;
    backupConfigured: boolean;
};
export type Dashboard = {
    health: Health;
    incidents: Incident[];
    open: number;
    critical: number;
    recentLogs: Log[];
    notificationStats: Record<string, number>;
};
let csrf = "";
export async function request<T>(
    url: string,
    method = "GET",
    body?: unknown,
): Promise<T> {
    if (method !== "GET" && !csrf) {
        const r = await fetch("/auth/csrf", { credentials: "same-origin" });
        if (!r.ok) throw Error("Oturum doğrulanamadı");
        csrf = (await r.json()).token;
    }
    const r = await fetch(url, {
        method,
        credentials: "same-origin",
        headers: {
            ...(body !== undefined
                ? { "Content-Type": "application/json" }
                : {}),
            ...(method !== "GET" ? { "X-CSRF-TOKEN": csrf } : {}),
        },
        body: body !== undefined ? JSON.stringify(body) : undefined,
    });
    if (r.status === 401) {
        window.dispatchEvent(new Event("session-expired"));
        throw Error("Oturum sona erdi. Tekrar giriş yapın.");
    }
    if (!r.ok) {
        let message =
            r.status === 403
                ? "Bu işlem için yetkiniz yok."
                : `İşlem başarısız (${r.status})`;
        try {
            message = (await r.json()).error ?? message;
        } catch {}
        throw Error(message);
    }
    if (url === "/auth/demo" || url === "/auth/logout") csrf = "";
    return r.status === 204
        ? (undefined as T)
        : await r.text().then((x) => (x ? JSON.parse(x) : undefined));
}
export const time = (s?: string) =>
    s
        ? new Date(s).toLocaleString("tr-TR", {
              timeZone: "Europe/Istanbul",
              dateStyle: "short",
              timeStyle: "medium",
          })
        : "Henüz yok";
export const kinds: Record<string, string> = {
    SecurityUpdate: "Bağımlılık güvenlik uyarısı",
    FailedUser: "Hesaba yoğun deneme",
    PasswordSpray: "IP üzerinden hesap tarama",
    TenantBurst: "Şirket geneli saldırı",
    SuccessAfterFailures: "Deneme sonrası başarı",
    DeviceCount: "Cihaz sayısı",
    NewDevice: "Yeni cihaz",
    DirectoryChange: "Dizin değişikliği",
    MailForwarding: "Mail yönlendirme",
};
export const levels: Record<string, string> = {
    Low: "Düşük",
    Medium: "Orta",
    High: "Yüksek",
    Critical: "Kritik",
};
export const statuses: Record<string, string> = {
    Open: "Açık",
    Investigating: "İnceleniyor",
    Resolved: "Çözüldü",
    FalsePositive: "Yanlış alarm",
};
