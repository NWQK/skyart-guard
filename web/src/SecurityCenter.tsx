import { useEffect, useState } from "react";
import { request, time } from "./api";
import type { Settings } from "./api";
type Access = { id: string; at: string; actor: string; event: string; ip: string; userAgent: string; session: string; entraDeviceId?: string; method: string; path: string; status: number };
type Preview = { at: string; evidenceCount: number; notice: string; events: { ruleName: string; summary: string; count: number; accounts: { userId: string; action: string; manualBlock?: string; automaticBlock?: string }[] }[] };
export function SecurityCenter({ settings, update, onError }: { settings: Settings; update: (s: Settings) => void; onError: (s: string) => void }) {
    const [page, setPage] = useState(1), [actor, setActor] = useState(""), [rows, setRows] = useState<{ items: Access[]; total: number } | null>(null);
    const [recipients, setRecipients] = useState((settings.panelLoginRecipients ?? []).join(", "));
    useEffect(() => { if (JSON.stringify(recipients.split(",").map(s => s.trim()).filter(Boolean)) !== JSON.stringify(settings.panelLoginRecipients ?? [])) setRecipients((settings.panelLoginRecipients ?? []).join(", ")); }, [settings.panelLoginRecipients]);
    const [preview, setPreview] = useState<Preview | null>(null), [busy, setBusy] = useState(false), [ago, setAgo] = useState(0);
    useEffect(() => { let current = true; request<{items:Access[];total:number}>(`/api/panel-access?page=${page}&actor=${encodeURIComponent(actor)}`).then(x => { if (current) setRows(x); }).catch(e => onError(e.message)); return () => { current = false; }; }, [page, actor]);
    async function simulate() {
        setBusy(true); setPreview(null);
        try { setPreview(await request<Preview>("/api/response/preview", "POST", { at: new Date(Date.now() - ago * 60000).toISOString(), settings })); }
        catch (e) { onError((e as Error).message); } finally { setBusy(false); }
    }
    return <div className="operations">
        <section className="panel"><h2>Müdahale ön izlemesi</h2><p>Ekrandaki ayar taslağını geçmiş kayıtlara uygular. Hesap değişikliği, olay veya e-posta oluşturmaz; çalıştırma denetim geçmişine yazılır.</p>
            <label>Kaç dakika önceki an incelensin? <input type="number" min={0} max={settings.rawRetentionDays * 1440} value={ago} onChange={e => setAgo(Math.max(0, Math.min(settings.rawRetentionDays * 1440, Number(e.target.value))))} /></label>
            <button className="primary" disabled={busy} onClick={simulate}>{busy ? "Hesaplanıyor…" : "Taslakla ön izleme yap"}</button>
            {preview && <><p>{time(preview.at)} · {preview.evidenceCount} kanıt kaydı · {preview.events.length} tetiklenme</p><p>{preview.notice}</p>{preview.events.map((e, n) => <article key={n} className="panel"><h3>{e.ruleName}</h3><p>{e.summary}</p>{e.accounts.length === 0 && <p>Hesap kimliği bulunmadığından hesaba müdahale yok.</p>}{e.accounts.map(a => <p key={a.userId}>{a.userId} · {a.action}<br />Elle: {a.manualBlock ?? "Uygun aday; son kontroller işlem anında yapılır."}<br />Otomatik: {a.automaticBlock ?? "Uygun aday; son kontroller işlem anında yapılır."}</p>)}</article>)}</>}
        </section>
        <section className="panel"><h2>Panel giriş bildirimleri</h2><p>Her başarılı panel girişinde aşağıdaki IT alıcılarına Microsoft mail kanalıyla bildirim kuyruğa alınır. Teslimat ekranından izleyin. Boş bırakılırsa bildirim kapalıdır; giriş kaydı tutulmaya devam eder. Düzenlemeyi üstteki Kaydet ile uygulayın.</p>
            <label>IT alıcıları (virgülle ayırın)<input value={recipients} onChange={e => { setRecipients(e.target.value); update({ ...settings, panelLoginRecipients: e.target.value.split(",").map(s => s.trim()).filter(Boolean) }); }} /></label>
            <p>Yetkili cihaz koşulunu Entra Conditional Access ile uygulayın. IP, tarayıcı ve cihaz beyanı donanım kimliğini kanıtlamaz. Uygulamaya kullanıcı/rol ataması zorunlu olmalıdır.</p>
        </section>
        <section className="panel"><h2>Panel erişim kayıtları</h2><p>Başarılı giriş/çıkışlar ve API istekleri kaydedilir. Engellenen istekler IP başına dakikada bir örneklenir. Sorgu parametreleri, istek gövdeleri, parolalar ve tokenlar kayda alınmaz.</p>
            <label>Kullanıcı nesne kimliği<input value={actor} onChange={e => { setPage(1); setActor(e.target.value); }} /></label>
            <div className="table-scroll"><table><thead><tr><th>Zaman</th><th>Kullanıcı / oturum</th><th>Cihaz beyanı</th><th>İstek / sonuç</th></tr></thead><tbody>{rows?.items.map(r => <tr key={r.id}><td>{time(r.at)}</td><td>{r.actor}<br /><small>{r.session || "Oturum yok"}</small></td><td>{r.ip}<br /><small>{r.userAgent}</small><br />{r.entraDeviceId || "Entra cihaz beyanı yok"}</td><td>{r.event} · {r.status}<br />{r.method} {r.path}</td></tr>)}</tbody></table></div>
            <button disabled={page <= 1} onClick={() => setPage(page - 1)}>Önceki</button><span> Sayfa {page} · {rows?.total ?? 0} kayıt </span><button disabled={!rows || page * 25 >= rows.total} onClick={() => setPage(page + 1)}>Sonraki</button>
        </section>
        <section className="panel"><h2>Yedekleme ve geri yükleme sihirbazı</h2><p>Sunucuda Başlat → Skyart Guard → Yedekleme ve Kurtarma üzerinden açılır. Windows yöneticisi yetkisi gerektirir; veritabanı yönetici parolası web paneline girilmez.</p><p>Yedek parola ile şifrelenir. Geri yükleme mevcut veritabanını değiştirmeden ayrı bir hedef oluşturur. DPAPI yapılandırması aynı Windows kurulumu için geçerlidir; başka sunucuda kurulum bilgilerini yeniden girin. Kurtarılan veritabanında müdahaleler ve eski bekleyen e-postalar iptal edilir.</p></section>
    </div>;
}
