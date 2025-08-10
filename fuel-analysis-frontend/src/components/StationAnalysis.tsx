import React, { useState, useEffect } from 'react';
import { BarChart, Bar, XAxis, YAxis, CartesianGrid, Tooltip, ResponsiveContainer } from 'recharts';
import { analysisService } from '../services/api';
import type { IstasyonAnalizi } from '../types';

const StationAnalysis: React.FC = () => {
  const [stations, setStations] = useState<IstasyonAnalizi[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    const fetchStations = async () => {
      try {
        const data = await analysisService.getStationAnalysis();
        setStations(data);
      } catch (err) {
        setError('Veriler yüklenirken hata oluştu');
      } finally {
        setLoading(false);
      }
    };

    fetchStations();
  }, []);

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

  const topStations = stations.slice(0, 10);

  return (
    <div className="main-content">
      <div className="content-header">
        <h1 className="content-title">İstasyon Analizi</h1>
        <p className="content-subtitle">İstasyon bazında yakıt dolum analizi</p>
      </div>

      <div className="stats-grid">
        <div className="stat-card">
          <div className="stat-title">Toplam İstasyon</div>
          <div className="stat-value">{stations.length}</div>
          <div className="stat-change">Analiz edilen</div>
        </div>
        
        <div className="stat-card">
          <div className="stat-title">Toplam Doldurum</div>
          <div className="stat-value">
            {stations.reduce((sum, station) => sum + station.doldurumSayisi, 0).toLocaleString()}
          </div>
          <div className="stat-change">Tüm istasyonlar</div>
        </div>
        
        <div className="stat-card">
          <div className="stat-title">Toplam Yakıt</div>
          <div className="stat-value">
            {stations.reduce((sum, station) => sum + station.toplamLitre, 0).toFixed(1)}L
          </div>
          <div className="stat-change">Tüm istasyonlar</div>
        </div>
        
        <div className="stat-card">
          <div className="stat-title">Ortalama/İstasyon</div>
          <div className="stat-value">
            {(stations.reduce((sum, station) => sum + station.doldurumSayisi, 0) / stations.length).toFixed(1)}
          </div>
          <div className="stat-change">Doldurum sayısı</div>
        </div>
      </div>

      <div className="chart-container">
        <h3 className="chart-title">En Çok Doldurum Yapılan İstasyonlar (İlk 10)</h3>
        <ResponsiveContainer width="100%" height={400}>
          <BarChart data={topStations} layout="horizontal">
            <CartesianGrid strokeDasharray="3 3" />
            <XAxis type="number" />
            <YAxis dataKey="istasyonAdi" type="category" width={150} />
            <Tooltip />
            <Bar dataKey="doldurumSayisi" fill="#667eea" />
          </BarChart>
        </ResponsiveContainer>
      </div>

      <div className="table-container">
        <div className="table-header">
          <h2 className="table-title">İstasyon Performans Listesi</h2>
        </div>

        <div style={{ overflowX: 'auto' }}>
          <table className="table">
            <thead>
              <tr>
                <th>İstasyon Adı</th>
                <th>Doldurum Sayısı</th>
                <th>Toplam Litre</th>
                <th>Ortalama Litre</th>
                <th>Performans</th>
              </tr>
            </thead>
            <tbody>
              {stations.map((station, index) => {
                const average = station.toplamLitre / station.doldurumSayisi;
                const performance = average < 3 ? 'Düşük' : average < 6 ? 'Orta' : 'Yüksek';
                const performanceColor = average < 3 ? '#dc2626' : average < 6 ? '#f59e0b' : '#10b981';
                
                return (
                  <tr key={index}>
                    <td style={{ fontWeight: 'bold' }}>{station.istasyonAdi}</td>
                    <td>{station.doldurumSayisi.toLocaleString()}</td>
                    <td>{station.toplamLitre.toFixed(1)}L</td>
                    <td>{average.toFixed(1)}L</td>
                    <td>
                      <span style={{
                        padding: '4px 8px',
                        borderRadius: '4px',
                        fontSize: '12px',
                        fontWeight: 'bold',
                        color: 'white',
                        backgroundColor: performanceColor
                      }}>
                        {performance}
                      </span>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>

        <div style={{ padding: '20px', textAlign: 'center', color: '#666' }}>
          Toplam {stations.length} istasyon analiz edildi
        </div>
      </div>
    </div>
  );
};

export default StationAnalysis; 