import React, { useState, useEffect } from 'react';
import { api } from '../services/api';

interface ExcelData {
  tarih: string;
  gunIciSira: number;
  saat: number;
  dakika: number;
  saniye: number;
  satisBaslangic: string;
  satisBitis: string;
  plaka: string;
  litre: number;
  tutar: number;
  istasyonAdi: string;
  filoAdi: string;
  pompaAdi: string;
}

interface PaginationInfo {
  currentPage: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

const ExcelDataViewer: React.FC = () => {
  const [data, setData] = useState<ExcelData[]>([]);
  const [loading, setLoading] = useState(true);
  const [pagination, setPagination] = useState<PaginationInfo>({
    currentPage: 1,
    pageSize: 20,
    totalCount: 0,
    totalPages: 0
  });
  const [showReport, setShowReport] = useState(false);
  const [reportContent, setReportContent] = useState('');

  useEffect(() => {
    loadExcelData(1);
  }, []);

  const loadExcelData = async (page = 1) => {
    try {
      setLoading(true);
      const response = await api.get(`/analysis/excel-data?page=${page}&pageSize=20`);
      setData(response.data.data);
      setPagination(response.data.pagination);
    } catch (error) {
      console.error('Excel verileri yüklenirken hata:', error);
    } finally {
      setLoading(false);
    }
  };

  const loadReport = async () => {
    try {
      const response = await api.get('/analysis/report');
      setReportContent(response.data.content);
      setShowReport(true);
    } catch (error) {
      console.error('Rapor yüklenirken hata:', error);
    }
  };

  const downloadExcel = async () => {
    try {
      const response = await api.get('/analysis/download-excel', {
        responseType: 'blob'
      });
      
      const url = window.URL.createObjectURL(new Blob([response.data]));
      const link = document.createElement('a');
      link.href = url;
      link.setAttribute('download', 'yakit_analiz_0-10L.xlsx');
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.URL.revokeObjectURL(url);
    } catch (error) {
      console.error('Excel indirme hatası:', error);
    }
  };

  const downloadCsv = async () => {
    try {
      const response = await api.get('/analysis/download-csv', {
        responseType: 'blob'
      });
      
      const url = window.URL.createObjectURL(new Blob([response.data]));
      const link = document.createElement('a');
      link.href = url;
      link.setAttribute('download', 'yakit_analiz_0-10L.csv');
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.URL.revokeObjectURL(url);
    } catch (error) {
      console.error('CSV indirme hatası:', error);
    }
  };

  if (loading) {
    return (
      <div className="loading-container">
        <div className="loading-text">Veriler yükleniyor...</div>
      </div>
    );
  }

  // Rapor paneli - tablonun sağında gösterilecek
  const ReportPanel = () => (
    <div className="report-panel">
      <div className="report-header">
        <h2 className="report-title">Yakıt Analiz Raporu</h2>
        <button
          onClick={() => setShowReport(false)}
          className="btn btn-close"
          style={{ cursor: 'pointer' }}
        >
          ✕
        </button>
      </div>
      <div className="report-content">
        <pre className="report-text">
          {reportContent}
        </pre>
      </div>
    </div>
  );

  return (
    <div className="main-container">
      <div className="content-wrapper">
        <div className="card">
          <div className="header">
            <div>
              <h1 className="title">Yakıt Analiz Sistemi</h1>
              <p className="subtitle">0-10L Dolum Analizi - Excel Verileri</p>
            </div>
            <div className="button-group">
              <button
                onClick={loadReport}
                className="btn btn-success"
              >
                📄 Rapor Oku
              </button>
              <button
                onClick={downloadExcel}
                className="btn btn-excel"
              >
                📊 Excel İndir
              </button>
              <button
                onClick={downloadCsv}
                className="btn btn-csv"
              >
                📋 CSV İndir
              </button>
            </div>
          </div>

          <div className="content-layout">
            <div className="table-section">
              <div className="table-container">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Tarih</th>
                      <th>Saat</th>
                      <th>Plaka</th>
                      <th>Litre</th>
                      <th>Tutar (₺)</th>
                      <th>İstasyon Adı</th>
                      <th>Filo Adı</th>
                      <th>Pompa Adı</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.map((row, index) => (
                      <tr key={index}>
                        <td>{row.tarih || '-'}</td>
                        <td>{`${(row.saat || 0).toString().padStart(2, '0')}:${(row.dakika || 0).toString().padStart(2, '0')}:${(row.saniye || 0).toString().padStart(2, '0')}`}</td>
                        <td className="plaka">{row.plaka || '-'}</td>
                        <td>{(row.litre || 0).toFixed(2)}L</td>
                        <td>{(row.tutar || 0).toFixed(2)}₺</td>
                        <td>{row.istasyonAdi || '-'}</td>
                        <td>{row.filoAdi || '-'}</td>
                        <td>{row.pompaAdi || '-'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>

              <div className="pagination-container">
                <div className="record-count">
                  Toplam {pagination.totalCount} kayıt, {pagination.currentPage}/{pagination.totalPages} sayfa
                </div>
                <div className="pagination-controls">
                  <button
                    onClick={() => loadExcelData(1)}
                    disabled={pagination.currentPage === 1}
                    className="pagination-btn"
                  >
                    {'<<'}
                  </button>
                  <button
                    onClick={() => loadExcelData(pagination.currentPage - 1)}
                    disabled={pagination.currentPage === 1}
                    className="pagination-btn"
                  >
                    {'<'}
                  </button>
                  <span className="page-info">
                    {pagination.currentPage}
                  </span>
                  <button
                    onClick={() => loadExcelData(pagination.currentPage + 1)}
                    disabled={pagination.currentPage === pagination.totalPages}
                    className="pagination-btn"
                  >
                    {'>'}
                  </button>
                  <button
                    onClick={() => loadExcelData(pagination.totalPages)}
                    disabled={pagination.currentPage === pagination.totalPages}
                    className="pagination-btn"
                  >
                    {'>>'}
                  </button>
                </div>
              </div>
            </div>

            {showReport && <ReportPanel />}
          </div>
        </div>
      </div>
    </div>
  );
};

export default ExcelDataViewer; 