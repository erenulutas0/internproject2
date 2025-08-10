import React, { useState, useEffect } from 'react';
import { analysisService } from '../services/api';
import type { AnalysisData } from '../types';

const DataTable: React.FC = () => {
  const [data, setData] = useState<AnalysisData[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [searchTerm, setSearchTerm] = useState('');
  const [filteredData, setFilteredData] = useState<AnalysisData[]>([]);

  useEffect(() => {
    const fetchData = async () => {
      try {
        const response = await analysisService.getData();
        setData(response);
        setFilteredData(response);
      } catch (err) {
        setError('Veriler yüklenirken hata oluştu');
      } finally {
        setLoading(false);
      }
    };

    fetchData();
  }, []);

  useEffect(() => {
    const filtered = data.filter(item =>
      item.plaka.toLowerCase().includes(searchTerm.toLowerCase()) ||
      item.filoAdi.toLowerCase().includes(searchTerm.toLowerCase()) ||
      item.istasyonAdi.toLowerCase().includes(searchTerm.toLowerCase())
    );
    setFilteredData(filtered);
  }, [searchTerm, data]);

  const exportToCSV = () => {
    const headers = ['Plaka', 'Filo Adı', 'İstasyon Adı', 'Satış Başlangıç', 'Satış Bitiş', 'Litre', 'Tutar', 'Yakıt Tipi'];
    const csvContent = [
      headers.join(','),
      ...filteredData.map(item => [
        item.plaka,
        item.filoAdi,
        item.istasyonAdi,
        item.satisBaslangic,
        item.satisBitis,
        item.litre,
        item.tutar,
        item.yakıtTipi
      ].join(','))
    ].join('\n');

    const blob = new Blob([csvContent], { type: 'text/csv;charset=utf-8;' });
    const link = document.createElement('a');
    const url = URL.createObjectURL(blob);
    link.setAttribute('href', url);
    link.setAttribute('download', 'yakit_analiz_verileri.csv');
    link.style.visibility = 'hidden';
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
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
        <h1 className="content-title">Veri Analizi</h1>
        <p className="content-subtitle">0-10L Yakıt Dolum Verileri</p>
      </div>

      <div className="table-container">
        <div className="table-header">
          <h2 className="table-title">Yakıt Dolum Verileri</h2>
          <div className="table-controls">
            <input
              type="text"
              placeholder="Araç plakası, filo veya istasyon ara..."
              value={searchTerm}
              onChange={(e) => setSearchTerm(e.target.value)}
              className="search-input"
            />
            <button onClick={exportToCSV} className="btn-secondary">
              CSV İndir
            </button>
          </div>
        </div>

        <div style={{ overflowX: 'auto' }}>
          <table className="table">
            <thead>
              <tr>
                <th>Plaka</th>
                <th>Filo Adı</th>
                <th>İstasyon Adı</th>
                <th>Satış Başlangıç</th>
                <th>Satış Bitiş</th>
                <th>Litre</th>
                <th>Tutar</th>
                <th>Yakıt Tipi</th>
              </tr>
            </thead>
            <tbody>
              {filteredData.map((item, index) => (
                <tr key={index}>
                  <td>{item.plaka}</td>
                  <td>{item.filoAdi}</td>
                  <td>{item.istasyonAdi}</td>
                  <td>{new Date(item.satisBaslangic).toLocaleString('tr-TR')}</td>
                  <td>{new Date(item.satisBitis).toLocaleString('tr-TR')}</td>
                  <td>{item.litre.toFixed(2)}L</td>
                  <td>{item.tutar.toFixed(2)}₺</td>
                  <td>{item.yakıtTipi}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        <div style={{ padding: '20px', textAlign: 'center', color: '#666' }}>
          Toplam {filteredData.length} kayıt gösteriliyor
        </div>
      </div>
    </div>
  );
};

export default DataTable; 