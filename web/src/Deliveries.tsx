import { useEffect, useState } from "react";
import { request, time } from "./api";
type Delivery = {
    id: string;
    incidentId: string;
    recipient: string;
    backup: boolean;
    subject: string;
    status: string;
    attempts: number;
    createdAt: string;
    nextAttempt: string;
    sentAt?: string;
    error?: string;
};
const states: Record<string, string> = {
    Pending: "Bekliyor",
    Sent: "Sağlayıcı kabul etti",
    Failed: "Başarısız",
    Cancelled: "İptal edildi",
    Paused: "Duraklatıldı",
};
export function Deliveries({ onError }: { onError: (s: string) => void }) {
    const [page, setPage] = useState(1),
        [status, setStatus] = useState(""),
        [recipient, setRecipient] = useState(""),
        [channel, setChannel] = useState(""),
        [data, setData] = useState<{ items: Delivery[]; total: number }>({
            items: [],
            total: 0,
        });
    useEffect(() => {
        let active = true;
        const load = () => {
            const q = new URLSearchParams({ page: String(page), size: "25" });
            if (status) q.set("status", status);
            if (recipient) q.set("recipient", recipient);
            if (channel) q.set("backup", channel);
            request<typeof data>("/api/deliveries?" + q)
                .then((x) => {
                    if (active) setData(x);
                })
                .catch((e) => {
                    if (active) onError(e.message);
                });
        };
        const debounce = setTimeout(load, 250);
        const tick = setInterval(load, 15000);
        return () => {
            active = false;
            clearTimeout(debounce);
            clearInterval(tick);
        };
    }, [page, status, recipient, channel]);
    return (
        <section className="panel delivery-panel">
            <h2>Bildirim teslimat geçmişi</h2>
            <p>
                “Sağlayıcı kabul etti” gelen kutusuna teslim veya okunma kanıtı
                değildir. Mesaj içerikleri bu ekranda gösterilmez.
                Gönderilmiş/biten kuyruk geçmişi 30 gün saklanır.
            </p>
            <div className="delivery-filters">
                <label>
                    Durum
                    <select
                        aria-label="Durum"
                    value={status}
                        onChange={(e) => {
                            setStatus(e.target.value);
                            setPage(1);
                        }}
                    >
                        <option value="">Tümü</option>
                        {Object.entries(states).map(([k, v]) => (
                            <option key={k} value={k}>
                                {v}
                            </option>
                        ))}
                    </select>
                </label>
                <label>
                    Alıcı ara
                    <input
                        value={recipient}
                        onChange={(e) => {
                            setRecipient(e.target.value);
                            setPage(1);
                        }}
                    />
                </label>
                <label>
                    Kanal
                    <select
                        aria-label="Kanal"
                    value={channel}
                        onChange={(e) => {
                            setChannel(e.target.value);
                            setPage(1);
                        }}
                    >
                        <option value="">Tümü</option>
                        <option value="false">Microsoft</option>
                        <option value="true">Yedek SMTP</option>
                    </select>
                </label>
            </div>
            <div className="table-scroll">
                <table>
                    <thead>
                        <tr>
                            <th>Bildirim / alıcı</th>
                            <th>Kanal</th>
                            <th>Durum</th>
                            <th>Deneme</th>
                            <th>Zamanlar</th>
                            <th>Son hata</th>
                        </tr>
                    </thead>
                    <tbody>
                        {data.items.map((d) => (
                            <tr key={d.id}>
                                <td>
                                    <strong>{d.subject}</strong>
                                    <br />
                                    {d.recipient}
                                    <br />
                                    <small>{d.id}</small>
                                </td>
                                <td>{d.backup ? "Yedek SMTP" : "Microsoft"}</td>
                                <td>{states[d.status] || d.status}</td>
                                <td>{d.attempts}</td>
                                <td>
                                    Oluşturulma: {time(d.createdAt)}
                                    <br />
                                    {d.sentAt
                                        ? "Kabul: " + time(d.sentAt)
                                        : d.status === "Pending"
                                          ? "Sonraki deneme: " +
                                            time(d.nextAttempt)
                                          : "—"}
                                </td>
                                <td>{d.error || "—"}</td>
                            </tr>
                        ))}
                    </tbody>
                </table>
                {!data.items.length && <p>Kayıt bulunamadı.</p>}
            </div>
            <div className="delivery-pagination">
                <button
                    className="button secondary"
                    disabled={page <= 1}
                    onClick={() => setPage(page - 1)}
                >
                    Önceki
                </button>
                <span>
                    Sayfa {page} · {data.total} kayıt
                </span>
                <button
                    className="button secondary"
                    disabled={page * 25 >= data.total}
                    onClick={() => setPage(page + 1)}
                >
                    Sonraki
                </button>
            </div>
        </section>
    );
}
