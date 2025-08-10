import React, { useState, useEffect } from 'react';
import { analysisService } from '../services/api';

interface AnalysisStatus {
  isRunning: boolean;
  lastAnalysisTime: string | null;
  excelExists: boolean;
  excelPath: string;
  excelLastModified: string | null;
}

interface ExcelData {
  tarih: string;
  plaka: string;
  litre: number;
  tutar: number;
  aracRFID: string;
  isEmptyRow: boolean;
}

const PythonAnalysis: React.FC = () => {
  const [status, setStatus] = useState<AnalysisStatus | null>(null);
  const [excelData, setExcelData] = useState<ExcelData[]>([]);
  const [loading, setLoading] = useState(false);
  const [analysisRunning, setAnalysisRunning] = useState(false);
  const [error, setError] = useState('');
  const [currentPage, setCurrentPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [totalCount, setTotalCount] = useState(0);
  const pageSize = 20;

  useEffect(() => {
    fetchStatus();
    fetchExcelData();
  }, []);

  const fetchStatus = async () => {
    try {
      const statusData = await analysisService.getPythonAnalysisStatus();
      setStatus(statusData);
    } catch (err) {
      console.error('Durum bilgisi alınamadı:', err);
    }
  };

  const fetchExcelData = async (page: number = 1) => {
    try {
      setLoading(true);
      const response = await analysisService.getLatestExcelData(page, pageSize);
      
      if (response.success) {
        console.log('Excel data received:', response.data);
        setExcelData(response.data);
        setCurrentPage(response.pagination.currentPage);
        setTotalPages(response.pagination.totalPages);
        setTotalCount(response.pagination.totalCount);
      } else {
        setError('Excel verisi alınamadı');
      }
    } catch (err) {
      setError('Excel verisi yüklenirken hata oluştu');
    } finally {
      setLoading(false);
    }
  };

  const runAnalysis = async () => {
    try {
      setAnalysisRunning(true);
      setError('');
      
      const result = await analysisService.runPythonAnalysis();
      
      if (result.success) {
        alert('Python analizi başarıyla çalıştırıldı!');
        // Durumu ve verileri yenile
        await fetchStatus();
        await fetchExcelData();
      } else {
        setError(`Analiz hatası: ${result.error}`);
      }
    } catch (err) {
      setError('Analiz çalıştırılırken hata oluştu');
    } finally {
      setAnalysisRunning(false);
    }
  };

  const handlePageChange = (page: number) => {
    setCurrentPage(page);
    fetchExcelData(page);
  };

  const formatDate = (dateString: string | null) => {
    if (!dateString) return 'Bilinmiyor';
    return new Date(dateString).toLocaleString('tr-TR');
  };

  const formatCurrency = (amount: number) => {
    return new Intl.NumberFormat('tr-TR', {
      style: 'currency',
      currency: 'TRY'
    }).format(amount);
  };

  return (
    <div className="main-content">
      <div className="content-header">
        <h1 className="content-title">Python Yakıt Analizi</h1>
        <p className="content-subtitle">SQL Server'dan veri çekerek analiz yapar</p>
      </div>

      {/* Durum Kartı */}
      <div className="status-card">
        <h3>Analiz Durumu</h3>
        <div className="status-grid">
          <div className="status-item">
            <span className="status-label">Çalışma Durumu:</span>
            <span className={`status-value ${status?.isRunning ? 'running' : 'idle'}`}>
              {status?.isRunning ? 'Çalışıyor' : 'Beklemede'}
            </span>
          </div>
          <div className="status-item">
            <span className="status-label">Son Analiz:</span>
            <span className="status-value">
              {formatDate(status?.lastAnalysisTime)}
            </span>
          </div>
          <div className="status-item">
            <span className="status-label">Excel Dosyası:</span>
            <span className={`status-value ${status?.excelExists ? 'exists' : 'missing'}`}>
              {status?.excelExists ? 'Mevcut' : 'Bulunamadı'}
            </span>
          </div>
          <div className="status-item">
            <span className="status-label">Son Güncelleme:</span>
            <span className="status-value">
              {formatDate(status?.excelLastModified)}
            </span>
          </div>
        </div>
        
        <button 
          className={`run-analysis-btn ${analysisRunning ? 'running' : ''}`}
          onClick={runAnalysis}
          disabled={analysisRunning || status?.isRunning}
        >
          {analysisRunning ? 'Analiz Çalışıyor...' : 'Analizi Başlat'}
        </button>
      </div>

      {/* Hata Mesajı */}
      {error && (
        <div className="error-message">
          {error}
        </div>
      )}

      {/* Excel Verisi */}
      <div className="excel-data-section">
        <div className="section-header">
          <h3>Excel Verisi ({totalCount} kayıt)</h3>
          <div className="pagination-info">
            Sayfa {currentPage} / {totalPages}
          </div>
        </div>

        {loading ? (
          <div className="loading">Veriler yükleniyor...</div>
        ) : (
          <>
            <div className="table-container">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Tarih</th>
                    <th>Plaka</th>
                    <th>Litre</th>
                    <th>Tutar</th>
                    <th>Araç RFID</th>
                  </tr>
                </thead>
                <tbody>
                  {excelData.map((row, index) => (
                    <tr key={index} className={row.isEmptyRow ? 'empty-row' : ''}>
                      <td>{row.tarih || '-'}</td>
                      <td>{row.plaka || '-'}</td>
                      <td>{row.litre > 0 ? `${row.litre.toFixed(2)}L` : '-'}</td>
                      <td>{row.tutar > 0 ? formatCurrency(row.tutar) : '-'}</td>
                      <td>{row.aracRFID || '-'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            {/* Sayfalama */}
            {totalPages > 1 && (
              <div className="pagination">
                <button 
                  onClick={() => handlePageChange(currentPage - 1)}
                  disabled={currentPage === 1}
                  className="pagination-btn"
                >
                  Önceki
                </button>
                
                {Array.from({ length: Math.min(5, totalPages) }, (_, i) => {
                  const page = Math.max(1, Math.min(totalPages - 4, currentPage - 2)) + i;
                  return (
                    <button
                      key={page}
                      onClick={() => handlePageChange(page)}
                      className={`pagination-btn ${currentPage === page ? 'active' : ''}`}
                    >
                      {page}
                    </button>
                  );
                })}
                
                <button 
                  onClick={() => handlePageChange(currentPage + 1)}
                  disabled={currentPage === totalPages}
                  className="pagination-btn"
                >
                  Sonraki
                </button>
              </div>
            )}
          </>
        )}
      </div>

      <style>{`
        .main-content {
          padding: 20px;
        }

        .content-header {
          margin-bottom: 30px;
        }

        .content-title {
          font-size: 2rem;
          font-weight: bold;
          margin-bottom: 10px;
          color: #333;
        }

        .content-subtitle {
          color: #666;
          font-size: 1.1rem;
        }

        .status-card {
          background: white;
          border-radius: 10px;
          padding: 25px;
          margin-bottom: 30px;
          box-shadow: 0 2px 10px rgba(0,0,0,0.1);
        }

        .status-card h3 {
          margin-bottom: 20px;
          color: #333;
          font-size: 1.3rem;
        }

        .status-grid {
          display: grid;
          grid-template-columns: repeat(auto-fit, minmax(250px, 1fr));
          gap: 15px;
          margin-bottom: 25px;
        }

        .status-item {
          display: flex;
          justify-content: space-between;
          align-items: center;
          padding: 10px;
          background: #f8f9fa;
          border-radius: 5px;
        }

        .status-label {
          font-weight: 500;
          color: #555;
        }

        .status-value {
          font-weight: 600;
        }

        .status-value.running {
          color: #28a745;
        }

        .status-value.idle {
          color: #6c757d;
        }

        .status-value.exists {
          color: #28a745;
        }

        .status-value.missing {
          color: #dc3545;
        }

        .run-analysis-btn {
          background: #007bff;
          color: white;
          border: none;
          padding: 12px 25px;
          border-radius: 5px;
          font-size: 1rem;
          font-weight: 500;
          cursor: pointer;
          transition: all 0.3s ease;
        }

        .run-analysis-btn:hover:not(:disabled) {
          background: #0056b3;
        }

        .run-analysis-btn:disabled {
          background: #6c757d;
          cursor: not-allowed;
        }

        .run-analysis-btn.running {
          background: #ffc107;
          color: #333;
        }

        .error-message {
          background: #f8d7da;
          color: #721c24;
          padding: 15px;
          border-radius: 5px;
          margin-bottom: 20px;
          border: 1px solid #f5c6cb;
        }

        .excel-data-section {
          background: white;
          border-radius: 10px;
          padding: 25px;
          box-shadow: 0 2px 10px rgba(0,0,0,0.1);
        }

        .section-header {
          display: flex;
          justify-content: space-between;
          align-items: center;
          margin-bottom: 20px;
        }

        .section-header h3 {
          margin: 0;
          color: #333;
          font-size: 1.3rem;
        }

        .pagination-info {
          color: #666;
          font-size: 0.9rem;
        }

        .table-container {
          overflow-x: auto;
          margin-bottom: 20px;
        }

        .data-table {
          width: 100%;
          border-collapse: collapse;
          font-size: 0.9rem;
        }

        .data-table th,
        .data-table td {
          padding: 12px 8px;
          text-align: left;
          border-bottom: 1px solid #ddd;
        }

        .data-table th {
          background: #f8f9fa;
          font-weight: 600;
          color: #333;
        }

        .data-table tr:hover {
          background: #f8f9fa;
        }

        .data-table .empty-row {
          background: #f8f9fa;
          opacity: 0.6;
        }

        .loading {
          text-align: center;
          padding: 40px;
          color: #666;
          font-size: 1.1rem;
        }

        .pagination {
          display: flex;
          justify-content: center;
          gap: 10px;
          margin-top: 20px;
        }

        .pagination-btn {
          padding: 8px 12px;
          border: 1px solid #ddd;
          background: white;
          color: #333;
          cursor: pointer;
          border-radius: 4px;
          transition: all 0.3s ease;
        }

        .pagination-btn:hover:not(:disabled) {
          background: #f8f9fa;
        }

        .pagination-btn:disabled {
          opacity: 0.5;
          cursor: not-allowed;
        }

        .pagination-btn.active {
          background: #007bff;
          color: white;
          border-color: #007bff;
        }
      `}</style>
    </div>
  );
};

export default PythonAnalysis; 