import React, { useState, useEffect } from 'react';
import { analysisService } from '../services/api';

const Dashboard: React.FC = () => {
  const [error, setError] = useState('');
  const [tankInfo, setTankInfo] = useState<string | null>(null);
  const [tankRows, setTankRows] = useState<any[]>([]);

  const DEFAULT_TANK_COUNT = 8;
  const pick = (obj: any, ...keys: string[]) => {
    for (const k of keys) {
      const v = obj?.[k];
      if (v !== undefined && v !== null && String(v).length > 0) return v;
    }
    return undefined;
  };
  // Örnek veri: Kullanıcının paylaştığı tablo değerleri
  const SAMPLE_TANK_ROWS = [
    { IstasyonKodu: '-', IstasyonAdi: 'Sancaktepe Şantiyesi', Sehir: 'İSTANBUL', Ilce: 'SANCAKTEPE', TankNo: '1', Urun: 'Mtrn', Kapasite: '70000', YakitBrutLt: '1900,65', YakitNetLt: '1883,05', SuSeviyeMM: '23,30', Sicaklik: '26,00', YakitDurum: 'Bitiş Alarmı', SuDurum: 'Normal', DurumTarihi: '10.08.2025 23:00:00', DolulukYuzdesi: 2.72 },
    { IstasyonKodu: '-', IstasyonAdi: 'Ömerli Taş Ocağı', Sehir: 'İSTANBUL', Ilce: 'CEKMEKOY', TankNo: '1', Urun: 'Mtrn', Kapasite: '32000', YakitBrutLt: '458,02', YakitNetLt: '454,51', SuSeviyeMM: '22,84', Sicaklik: '24,10', YakitDurum: 'Bitiş Alarmı', SuDurum: 'Normal', DurumTarihi: '10.08.2025 23:00:00', DolulukYuzdesi: 1.43 },
    { IstasyonKodu: '-', IstasyonAdi: 'Ömerli Taş Ocağı', Sehir: 'İSTANBUL', Ilce: 'CEKMEKOY', TankNo: '2', Urun: 'Mtrn', Kapasite: '32000', YakitBrutLt: '398,58', YakitNetLt: '395,35', SuSeviyeMM: '20,87', Sicaklik: '24,60', YakitDurum: 'Bitiş Alarmı', SuDurum: 'Normal', DurumTarihi: '10.08.2025 23:00:00', DolulukYuzdesi: 1.25 },
    { IstasyonKodu: '-', IstasyonAdi: 'Ömerli Taş Ocağı', Sehir: 'İSTANBUL', Ilce: 'CEKMEKOY', TankNo: '3', Urun: 'Mtrn', Kapasite: '32000', YakitBrutLt: '455,10', YakitNetLt: '451,77', SuSeviyeMM: '22,45', Sicaklik: '23,70', YakitDurum: 'Bitiş Alarmı', SuDurum: 'Normal', DurumTarihi: '10.08.2025 23:00:00', DolulukYuzdesi: 1.42 },
    { IstasyonKodu: '-', IstasyonAdi: 'Ömerli Taş Ocağı', Sehir: 'İSTANBUL', Ilce: 'CEKMEKOY', TankNo: '4', Urun: 'Mtrn', Kapasite: '32000', YakitBrutLt: '18382,04', YakitNetLt: '18197,34', SuSeviyeMM: '19,97', Sicaklik: '26,93', YakitDurum: 'Normal', SuDurum: 'Normal', DurumTarihi: '10.08.2025 23:00:00', DolulukYuzdesi: 57.44 },
    { IstasyonKodu: '-', IstasyonAdi: 'D100 Ümraniye Şantiyesi', Sehir: 'İSTANBUL', Ilce: 'UMRANIYE', TankNo: '1', Urun: 'Mtrn', Kapasite: '12000', YakitBrutLt: '1269,47', YakitNetLt: '1255,04', SuSeviyeMM: '33,93', Sicaklik: '28,50', YakitDurum: 'Bitiş Alarmı', SuDurum: 'Normal', DurumTarihi: '10.08.2025 23:00:00', DolulukYuzdesi: 10.58 },
    { IstasyonKodu: '-', IstasyonAdi: 'Tekirdağ Muratlı', Sehir: 'TEKİRDAĞ', Ilce: 'MURATLI', TankNo: '1', Urun: 'Mtrn', Kapasite: '45000', YakitBrutLt: '28552,00', YakitNetLt: '28237,06', SuSeviyeMM: '17,73', Sicaklik: '28,10', YakitDurum: 'Normal', SuDurum: 'Normal', DurumTarihi: '10.08.2025 22:00:00', DolulukYuzdesi: 63.45 },
    { IstasyonKodu: '-', IstasyonAdi: 'Kütahya Maden', Sehir: 'KÜTAHYA', Ilce: 'TAVŞANLI', TankNo: '1', Urun: 'Mtrn', Kapasite: '50000', YakitBrutLt: '17344,87', YakitNetLt: '17220,73', SuSeviyeMM: '18,96', Sicaklik: '23,50', YakitDurum: 'Normal', SuDurum: 'Normal', DurumTarihi: '10.08.2025 22:00:00', DolulukYuzdesi: 34.69 },
  ];
  const buildPlaceholders = (n: number) =>
    Array.from({ length: n }, (_, i) => ({
      IstasyonKodu: '-','IstasyonAdi': '-', TankNo: String(i + 1), Urun: '-',
      Kapasite: '0', YakitBrutLt: '0', YakitNetLt: '0',
      SuSeviyeMM: '0', Sicaklik: '0', YakitDurum: '-', SuDurum: '-',
      Sehir: '-', Ilce: '-', DurumTarihi: '-', DolulukYuzdesi: 0
    }));

  useEffect(() => {
    (async () => {
      try {
        // Önce örnek veriyi göster; gerçek veri gelirse üzerine yazılır
        setTankRows(SAMPLE_TANK_ROWS);
        const isValidRow = (r: any) => {
          const cap = pick(r,'Kapasite','Kapasitesi');
          const net = pick(r,'YakitNetLt','Yakıt (Net lt)');
          const st = pick(r,'IstasyonAdi','İstasyon Adı');
          return Boolean(cap || net || st);
        };
        // Önce var olan veriyi getir (daha önce indirilmiş olabilir)
        try {
          const latest0 = await analysisService.getLatestTankStatusData(1, 200);
          if (latest0.success && latest0.data.length > 0 && latest0.data.some(isValidRow)) { setTankRows(latest0.data); setTankInfo('Tank verileri yüklendi'); return; }
        } catch {}

        setTankInfo('Tank Son Durum raporu başlatılıyor...');
        const res = await analysisService.runTankStatusScrape();
        setTankInfo(res.success ? `İndirildi: ${res.fileName ?? ''}` : (res.message || 'Tank Son Durum raporu indirilemedi'));
        const tryFetch = async (attempt = 0) => {
          try {
            const latest = await analysisService.getLatestTankStatusData(1, 200, res.fileName);
            if (latest.success && latest.data.length > 0 && latest.data.some(isValidRow)) { setTankRows(latest.data); setTankInfo('Tank verileri yüklendi'); return; }
          } catch {}
          if (attempt < 20) setTimeout(() => tryFetch(attempt + 1), 1000);
        };
        tryFetch();
      } catch (e: any) {
        setTankInfo(e?.response?.data?.message || 'Tank Son Durum raporu indirilemedi');
        try {
          const latest = await analysisService.getLatestTankStatusData(1, 200);
          if (latest.success && latest.data.length > 0 && latest.data.some(isValidRow)) { setTankRows(latest.data); setTankInfo('Tank verileri yüklendi'); }
          else { setTankRows(SAMPLE_TANK_ROWS); setTankInfo('Örnek veri yüklendi'); }
        } catch {}
      }
    })();
  }, []);

  if (error) {
    return <div className="error-message">{error}</div>;
  }

  const rowsToShow = (tankRows && tankRows.length > 0) ? tankRows : SAMPLE_TANK_ROWS;

  return (
    <div className="main-content">
      <h1 className="content-title" style={{marginBottom: 12}}>Dashboard</h1>
      <div style={{marginBottom: 16, color: '#4b5563'}}>{tankInfo || 'Tank durumu kontrol ediliyor...'}</div>

      <div style={{display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(380px, 1fr))', gap: 16}}>
        {rowsToShow.map((t, idx) => (
            <div key={idx} style={{background: '#fff', borderRadius: 10, boxShadow: '0 2px 8px rgba(0,0,0,0.1)'}}>
              <div style={{background: '#4f46e5', color: '#fff', padding: '12px 16px', borderTopLeftRadius: 10, borderTopRightRadius: 10, display: 'flex', justifyContent: 'space-between'}}>
                <div>Tank No: {pick(t,'TankNo','Tank','tankNo','tank') || '-'}</div>
                <div>{pick(t,'Urun','urun') || '-'}</div>
              </div>
              <div style={{padding: 14}}>
                <div style={{display: 'flex', justifyContent: 'space-between', marginBottom: 8, color: '#374151', fontWeight: 600}}>
                  <div>İstasyon Kod : {pick(t,'IstasyonKodu','İst Kod','İstKod','IstKod') || '-'}</div>
                  <div>{pick(t,'IstasyonAdi','İstasyon Adı','İstasyonAdi','stationName') || '-'}</div>
                </div>
                <div style={{display: 'grid', gridTemplateColumns: '180px 1fr', gap: 16, alignItems: 'center'}}>
                  {/* Basit doluluk görseli */}
                  <div style={{height: 160, border: '2px solid #e5e7eb', borderRadius: 8, position: 'relative', overflow: 'hidden'}}>
                    <div style={{position: 'absolute', bottom: 0, left: 0, right: 0, height: `${Math.max(0, Math.min(100, Number(t.DolulukYuzdesi || 0)))}%`, background: '#3b82f6'}} />
                    <div style={{position: 'absolute', top: 6, right: 8, background: '#111827', color: '#fff', padding: '2px 6px', borderRadius: 4, fontSize: 12}}>
                      {Number(t.DolulukYuzdesi || 0)}%
                    </div>
                  </div>
                  <div style={{fontSize: 14, color: '#111827'}}>
                    <div style={{display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 6}}>
                      <div>Kapasitesi</div><div style={{textAlign: 'right'}}>{pick(t,'Kapasite','Kapasitesi','capacity') || '-'}</div>
                      <div>Yakıt (Brüt lt)</div><div style={{textAlign: 'right'}}>{pick(t,'YakitBrutLt','Yakıt (Brüt lt)','Brüt','Brut','yakıtBrüt') || '-'}</div>
                      <div>Yakıt (Net lt)</div><div style={{textAlign: 'right'}}>{pick(t,'YakitNetLt','Yakıt (Net lt)','Net','yakıtNet') || '-'}</div>
                      <div>SuSeviyeMM</div><div style={{textAlign: 'right'}}>{pick(t,'SuSeviyeMM','Su (mm)','SuSeviye','suMm') || '-'}</div>
                      <div>Sıcaklık</div><div style={{textAlign: 'right'}}>{pick(t,'Sicaklik','Sıcaklık','temp') || '-'}</div>
                      <div>Yakıt Durum</div><div style={{textAlign: 'right'}}>{pick(t,'YakitDurum','Yakıt Durum','yakıtDurum') || '-'}</div>
                      <div>Su Durum</div><div style={{textAlign: 'right'}}>{pick(t,'SuDurum','suDurum') || '-'}</div>
                      <div>Şehir</div><div style={{textAlign: 'right'}}>{pick(t,'Sehir','Şehir','city') || '-'}</div>
                      <div>İlçe</div><div style={{textAlign: 'right'}}>{pick(t,'Ilce','İlçe','district') || '-'}</div>
                      <div>Güncelleme Zamanı</div><div style={{textAlign: 'right'}}>{pick(t,'DurumTarihi','Tarih','updatedAt') || '-'}</div>
                    </div>
                  </div>
                </div>
              </div>
            </div>
        ))}
      </div>
    </div>
  );
};

export default Dashboard; 