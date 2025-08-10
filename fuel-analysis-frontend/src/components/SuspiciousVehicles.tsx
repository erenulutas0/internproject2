import React, { useState, useEffect } from 'react';
import { analysisService } from '../services/api';
import type { SupheliArac } from '../types';

const SuspiciousVehicles: React.FC = () => {
  const [vehicles, setVehicles] = useState<SupheliArac[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    const fetchVehicles = async () => {
      try {
        const data = await analysisService.getSuspiciousVehicles();
        setVehicles(data);
      } catch (err) {
        setError('Veriler yüklenirken hata oluştu');
      } finally {
        setLoading(false);
      }
    };

    fetchVehicles();
  }, []);

  const getRiskLevel = (suspiciousCount: number) => {
    if (suspiciousCount >= 5) return { level: 'Yüksek', color: '#dc2626' };
    if (suspiciousCount >= 3) return { level: 'Orta', color: '#f59e0b' };
    return { level: 'Düşük', color: '#10b981' };
  };

  if (loading) {
    return (
      <div className="loading">
        <div className="spinner"></div>
      </div>
    );
  }

  if (error) {
    return <div className="error-message">{error}</div>;
  }

  return (
    <div className="main-content">
      <div className="content-header">
        <h1 className="content-title">Şüpheli Araçlar</h1>
        <p className="content-subtitle">Şüpheli yakıt dolum yapan araçların analizi</p>
      </div>

      <div className="stats-grid">
        <div className="stat-card">
          <div className="stat-title">Toplam Şüpheli Araç</div>
          <div className="stat-value">{vehicles.length}</div>
          <div className="stat-change">Tespit edilen</div>
        </div>
        
        <div className="stat-card">
          <div className="stat-title">Yüksek Risk</div>
          <div className="stat-value">
            {vehicles.filter(v => v.supheliDurumlar.length >= 5).length}
          </div>
          <div className="stat-change">5+ şüpheli durum</div>
        </div>
        
        <div className="stat-card">
          <div className="stat-title">Orta Risk</div>
          <div className="stat-value">
            {vehicles.filter(v => v.supheliDurumlar.length >= 3 && v.supheliDurumlar.length < 5).length}
          </div>
          <div className="stat-change">3-4 şüpheli durum</div>
        </div>
        
        <div className="stat-card">
          <div className="stat-title">Düşük Risk</div>
          <div className="stat-value">
            {vehicles.filter(v => v.supheliDurumlar.length < 3).length}
          </div>
          <div className="stat-change">1-2 şüpheli durum</div>
        </div>
      </div>

      <div className="table-container">
        <div className="table-header">
          <h2 className="table-title">Şüpheli Araç Listesi</h2>
        </div>

        <div style={{ overflowX: 'auto' }}>
          <table className="table">
            <thead>
              <tr>
                <th>Plaka</th>
                <th>Filo Adı</th>
                <th>Toplam Doldurum</th>
                <th>Toplam Litre</th>
                <th>Ortalama</th>
                <th>Risk Seviyesi</th>
                <th>Şüpheli Durumlar</th>
              </tr>
            </thead>
            <tbody>
              {vehicles.map((vehicle, index) => {
                const risk = getRiskLevel(vehicle.supheliDurumlar.length);
                return (
                  <tr key={index}>
                    <td style={{ fontWeight: 'bold' }}>{vehicle.plaka}</td>
                    <td>{vehicle.filoAdi}</td>
                    <td>{vehicle.toplamDoldurum}</td>
                    <td>{vehicle.toplamLitre.toFixed(1)}L</td>
                    <td>{vehicle.ortalama.toFixed(1)}L</td>
                    <td>
                      <span style={{
                        padding: '4px 8px',
                        borderRadius: '4px',
                        fontSize: '12px',
                        fontWeight: 'bold',
                        color: 'white',
                        backgroundColor: risk.color
                      }}>
                        {risk.level}
                      </span>
                    </td>
                    <td>
                      <div style={{ fontSize: '12px' }}>
                        {vehicle.supheliDurumlar.map((durum, idx) => (
                          <div key={idx} style={{ marginBottom: '2px' }}>
                            • {durum}
                          </div>
                        ))}
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>

        <div style={{ padding: '20px', textAlign: 'center', color: '#666' }}>
          Toplam {vehicles.length} şüpheli araç tespit edildi
        </div>
      </div>
    </div>
  );
};

export default SuspiciousVehicles; 