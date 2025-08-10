import React, { useState, useEffect } from 'react';
import { 
  Button, 
  Card, 
  CardContent, 
  CardHeader, 
  Typography, 
  Box, 
  Alert, 
  CircularProgress, 
  Paper,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow
} from '@mui/material';
import { DatePicker } from '@mui/x-date-pickers/DatePicker';
import { LocalizationProvider } from '@mui/x-date-pickers/LocalizationProvider';
import { AdapterDateFns } from '@mui/x-date-pickers/AdapterDateFns';
import { tr } from 'date-fns/locale';
import { analysisService } from '../services/api';
import Download from '@mui/icons-material/Download';

interface WebScrapingStatus {
  isRunning: boolean;
  lastScrapingTime: string | null;
  lastScrapedFile: string | null;
  error: string | null;
}

interface FileContent {
  success: boolean;
  fileName: string;
  fileSize: number;
  lastModified: string;
  content: string;
  contentType: string;
  isExcel?: boolean;
}

const WebScraping: React.FC = () => {
  const [startDate, setStartDate] = useState<Date | null>(new Date());
  const [endDate, setEndDate] = useState<Date | null>(new Date());
  const [loading, setLoading] = useState(false);
  const [status, setStatus] = useState<WebScrapingStatus | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const [fileContent, setFileContent] = useState<FileContent | null>(null);
  const [showFileContent, setShowFileContent] = useState(false);
  const [loadingFileContent, setLoadingFileContent] = useState(false);
  const [analysisLoading, setAnalysisLoading] = useState(false);
  const [analysisFileName, setAnalysisFileName] = useState<string | null>(null);
  const [tableData, setTableData] = useState<any[]>([]);
  const [tablePagination, setTablePagination] = useState<{ currentPage: number; pageSize: number; totalCount: number; totalPages: number } | null>(null);
  const [showTable, setShowTable] = useState(false);
  const [groupedRows, setGroupedRows] = useState<any[]>([]);
  const [currentFileName, setCurrentFileName] = useState<string | undefined>(undefined);
  const [history, setHistory] = useState<Array<{fileName: string; startDate: string; endDate: string; createdAt: string}>>([]);

  // load analysis history from session storage (clears when browser/tab closes)
  useEffect(() => {
    try {
      // cleanup any old localStorage leftovers
      try { localStorage.removeItem('analysisHistory010L'); } catch {}
      const raw = sessionStorage.getItem('analysisHistory010L');
      if (raw) setHistory(JSON.parse(raw));
    } catch {}
  }, []);

  const pushHistory = (entry: {fileName: string; startDate: string; endDate: string}) => {
    const newItem = { ...entry, createdAt: new Date().toISOString() };
    const next = [newItem, ...history].slice(0, 5);
    setHistory(next);
    sessionStorage.setItem('analysisHistory010L', JSON.stringify(next));
  };

  const toDateOnly = (d: Date) => {
    // YYYY-MM-DD (yerel güne sabitle, timezone kaymasını önle)
    const year = d.getFullYear();
    const month = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  };

  useEffect(() => {
    loadStatus();
    const interval = setInterval(loadStatus, 5000);
    return () => clearInterval(interval);
  }, []);

  const loadStatus = async () => {
    try {
      const statusData = await analysisService.getWebScrapingStatus();
      setStatus(statusData);
    } catch (err: any) {
      console.error('Status yüklenirken hata:', err);
    }
  };

  // Web scraping tetikleyici kaldırıldı (sadece 0-10L analizi kullanılacak)

  const handleRun010LAnalysis = async () => {
    if (!startDate || !endDate) {
      setError('Lütfen başlangıç ve bitiş tarihlerini seçin');
      return;
    }
    if (startDate >= endDate) {
      setError('Başlangıç tarihi bitiş tarihinden önce olmalıdır');
      return;
    }

    setAnalysisLoading(true);
    setError(null);
    setSuccess(null);
    setAnalysisFileName(null);

    try {
      const res = await analysisService.run010LAnalysis(
        toDateOnly(startDate),
        toDateOnly(endDate)
      );
      if (res.success && res.fileName) {
        setSuccess(res.message);
        setAnalysisFileName(res.fileName);
        // Analiz tamamlandıktan sonra tabloyu göstermeye hazırlık için önceki verileri temizle
        setShowTable(false);
        // Save to local history
        pushHistory({ fileName: res.fileName, startDate: toDateOnly(startDate), endDate: toDateOnly(endDate) });
      } else {
        setError(res.message || res.error || '0-10L analizi başarısız');
      }
    } catch (err: any) {
      setError(err.response?.data?.message || '0-10L analizi sırasında hata oluştu');
    } finally {
      setAnalysisLoading(false);
    }
  };

  const handleDownload010L = async () => {
    try {
      const fileName = analysisFileName || '0-10L analiz.xlsx';
      const blob = analysisFileName
        ? await analysisService.download010L(fileName)
        : await analysisService.download010LDefault();
      const url = window.URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = fileName;
      document.body.appendChild(a);
      a.click();
      window.URL.revokeObjectURL(url);
      document.body.removeChild(a);
    } catch {
      setError('0-10L Excel dosyası indirilirken hata oluştu');
    }
  };

  const loadLatestTable = async (page: number = 1, preferredFile?: string) => {
    try {
      // Hedef dosya: önce verilen tercih, yoksa mevcut seçim
      const targetFile = preferredFile ?? currentFileName;
      if (preferredFile) setCurrentFileName(preferredFile);

      const res = await analysisService.getLatestExcelData(page, 20, targetFile);
      if (res.success) {
        setTableData(res.data);
        setTablePagination(res.pagination);
        setShowTable(true);
        // Excel'deki gibi gün bazlı grup başlıkları ve aralarda boşluk oluştur
        const rows: any[] = [];
        const dateOnlyStr = (src: any) => {
          const s = (src || '').toString();
          if (!s) return '';
          const first = s.split(' ')[0];
          if (/^\d{1,2}\.\d{1,2}\.\d{4}$/.test(first)) return first;
          const d = new Date(s);
          if (!isNaN(d.getTime())) {
            const dd = String(d.getDate()).padStart(2, '0');
            const mm = String(d.getMonth() + 1).padStart(2, '0');
            const yy = d.getFullYear();
            return `${dd}.${mm}.${yy}`;
          }
          return first;
        };
        const toDayKey = (r: any) => {
          const src = (r.tarih || r.satisBaslangic || '').toString();
          if (!src) return '';
          const first = src.split(' ')[0];
          // dd.MM.yyyy benzeri ise direkt kullan, değilse Date ile biçimle
          if (/^\d{1,2}\.\d{1,2}\.\d{4}$/.test(first)) return first;
          const d = new Date(src);
          if (!isNaN(d.getTime())) {
            const dd = String(d.getDate()).padStart(2, '0');
            const mm = String(d.getMonth() + 1).padStart(2, '0');
            const yy = d.getFullYear();
            return `${dd}.${mm}.${yy}`;
          }
          return first;
        };
        const groups = new Map<string, any[]>();
        for (const r of res.data) {
          const key = toDayKey(r);
          if (!groups.has(key)) groups.set(key, []);
          groups.get(key)!.push(r);
        }
        // Gün sırasını, her grubun ilk satırının tarihine göre sırala (artan)
        const orderedKeys = Array.from(groups.keys()).sort((a, b) => {
          const pa = a.split('.');
          const pb = b.split('.');
          const da = new Date(parseInt(pa[2] || '0'), parseInt(pa[1] || '1') - 1, parseInt(pa[0] || '1'));
          const db = new Date(parseInt(pb[2] || '0'), parseInt(pb[1] || '1') - 1, parseInt(pb[0] || '1'));
          return da.getTime() - db.getTime();
        });
        orderedKeys.forEach((key, idx) => {
          const items = groups.get(key)!;
          // Grup başlığı
          rows.push({ __type: 'header', text: `${key} (Toplam: ${items.length} doldurum)` });
          // Satırlar
           items.forEach((it) => rows.push({ __type: 'row', ...it, tarih: dateOnlyStr(it.tarih) }));
          // Araya boşluk
          if (idx < orderedKeys.length - 1) rows.push({ __type: 'spacer' });
        });
        setGroupedRows(rows);
      }
    } catch (e) {
      setError('Tablo verileri yüklenirken hata oluştu');
    }
  };

  const handleDownloadFile = async (fileName: string) => {
    try {
      // Sadece dosya adını al (tam yol değil)
      const justFileName = fileName.split('\\').pop()?.split('/').pop() || fileName;
      const blob = await analysisService.downloadScrapedFile(justFileName);
      const url = window.URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = justFileName;
      document.body.appendChild(a);
      a.click();
      window.URL.revokeObjectURL(url);
      document.body.removeChild(a);
    } catch (err: any) {
      setError('Dosya indirme sırasında hata oluştu');
    }
  };

  // file content viewer currently unused

  const formatFileSize = (bytes: number) => {
    if (bytes === 0) return '0 Bytes';
    const k = 1024;
    const sizes = ['Bytes', 'KB', 'MB', 'GB'];
    const i = Math.floor(Math.log(bytes) / Math.log(k));
    return parseFloat((bytes / Math.pow(k, i)).toFixed(2)) + ' ' + sizes[i];
  };

  const parseCSVContent = (content: string) => {
    const lines = content.split('\n');
    if (lines.length === 0) return { headers: [], rows: [] };
    
    const headers = lines[0].split(',').map(h => h.trim());
    const rows = lines.slice(1).filter(line => line.trim()).map(line => {
      const values = line.split(',').map(v => v.trim());
      const row: any = {};
      headers.forEach((header, index) => {
        row[header] = values[index] || '';
      });
      return row;
    });
    
    return { headers, rows };
  };

  // format helper (unused)

  return (
    <LocalizationProvider dateAdapter={AdapterDateFns} adapterLocale={tr}>
      <Box sx={{ p: 3 }}>
        <Box sx={{ display: 'flex', justifyContent: 'center', mb: 1 }}>
          <Box
            sx={{
              px: 3,
              py: 1.25,
              borderRadius: 3,
              color: '#fff',
              background: 'linear-gradient(90deg, rgba(37,99,235,0.9) 0%, rgba(124,58,237,0.9) 100%)',
              boxShadow: '0 10px 30px rgba(31,38,135,.25)',
              border: '1px solid rgba(255,255,255,.15)',
              backdropFilter: 'blur(6px)'
            }}
          >
            <Typography
              variant="h4"
              gutterBottom={false}
              sx={{ m: 0, fontWeight: 800, letterSpacing: 0.6 }}
            >
              0-10L Analiz
            </Typography>
          </Box>
        </Box>
        
        <Card sx={{ mb: 3, borderRadius: 3, boxShadow: '0 10px 30px rgba(31,38,135,.15)' }}>
          <CardHeader title="Analiz Parametreleri" sx={{ pb: 0 }} />
          <CardContent>
            <Box sx={{ display: 'flex', gap: 2, mb: 2 }}>
              <DatePicker
                label="Başlangıç Tarihi"
                value={startDate}
                onChange={(newValue) => setStartDate(newValue)}
                slotProps={{ textField: { fullWidth: true } }}
              />
              <DatePicker
                label="Bitiş Tarihi"
                value={endDate}
                onChange={(newValue) => setEndDate(newValue)}
                slotProps={{ textField: { fullWidth: true } }}
              />
            </Box>
            
            <Box sx={{ display: 'flex', gap: 2, flexDirection: { xs: 'column', sm: 'row' } }}>
              <Button
                variant="contained"
                onClick={handleRun010LAnalysis}
                disabled={analysisLoading}
                fullWidth
                sx={{
                  background: 'linear-gradient(90deg,#2563eb 0%, #7c3aed 100%)',
                  color: '#fff',
                  fontWeight: 700,
                  letterSpacing: 0.4,
                  '&:hover': { opacity: 0.9, background: 'linear-gradient(90deg,#2563eb 0%, #7c3aed 100%)' }
                }}
              >
                {analysisLoading ? 'Analiz Çalışıyor...' : 'Analiz Et'}
              </Button>
            </Box>

            {error && (
              <Alert severity="error" sx={{ mb: 2 }}>
                {error}
              </Alert>
            )}

            {success && (
              <Alert severity="success" sx={{ mb: 2 }}>
                {success}
              </Alert>
            )}

            {analysisFileName && (
              <Box sx={{ display: 'flex', gap: 2, justifyContent: 'center', flexWrap: 'wrap' }}>
                <Button variant="contained" color="success" onClick={handleDownload010L}>
                  0-10L Analizini İndir
                </Button>
                <Button
                  variant="outlined"
                  onClick={() => loadLatestTable(1, analysisFileName || undefined)}
                >
                  Analizi Tabloda Görüntüle
                </Button>
              </Box>
            )}
          </CardContent>
        </Card>

        {/* Veri Kaynağı bölümü kaldırıldı */}

        {history.length > 0 && (
          <Card sx={{ mt: 3 }}>
            <CardHeader title="Son 5 0-10L Analizi" />
            <CardContent>
              <TableContainer component={Paper}>
                <Table size="small">
                  <TableHead>
                    <TableRow>
                      <TableCell>Dosya</TableCell>
                      <TableCell>Aralık</TableCell>
                      <TableCell>Oluşturma</TableCell>
                      <TableCell align="right">İşlemler</TableCell>
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {history.map((h, i) => (
                      <TableRow key={i}>
                        <TableCell>{h.fileName}</TableCell>
                        <TableCell>{h.startDate} → {h.endDate}</TableCell>
                        <TableCell>{new Date(h.createdAt).toLocaleString('tr-TR')}</TableCell>
                        <TableCell align="right">
                          <Button size="small" onClick={() => loadLatestTable(1, h.fileName)}>Tabloda Gör</Button>
                          <Button size="small" onClick={async () => {
                            try {
                              const blob = await analysisService.download010L(h.fileName);
                              const url = window.URL.createObjectURL(blob);
                              const a = document.createElement('a');
                              a.href = url; a.download = h.fileName; document.body.appendChild(a); a.click(); window.URL.revokeObjectURL(url); document.body.removeChild(a);
                            } catch {}
                          }}>İndir</Button>
                        </TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </TableContainer>
            </CardContent>
          </Card>
        )}

        {showTable && (
          <Card sx={{ mt: 3 }}>
            <CardHeader title="Analiz Verileri" subheader={history[0] ? `${history[0].startDate} → ${history[0].endDate}` : undefined} />
            <CardContent>
              <TableContainer component={Paper} sx={{ maxHeight: 420 }}>
                <Table stickyHeader size="small">
                  <TableHead>
                    <TableRow>
                      <TableCell>Tarih</TableCell>
                      <TableCell>Satış Başlangıç</TableCell>
                      <TableCell>Satış Bitiş</TableCell>
                      <TableCell>Plaka</TableCell>
                      <TableCell>Litre</TableCell>
                      <TableCell>Tutar</TableCell>
                      <TableCell>İstasyon Adı</TableCell>
                      <TableCell>Filo Adı</TableCell>
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {(groupedRows.length ? groupedRows : tableData).map((row: any, idx: number) => {
                      if (row.__type === 'header') {
                        return (
                          <TableRow key={`h-${idx}`}>
                            <TableCell colSpan={8} sx={{ fontWeight: 'bold', backgroundColor: '#fafafa' }}>
                              {row.text}
                            </TableCell>
                          </TableRow>
                        );
                      }
                      if (row.__type === 'spacer') {
                        return (
                          <TableRow key={`s-${idx}`}>
                            <TableCell colSpan={8} sx={{ p: 0.5 }}></TableCell>
                          </TableRow>
                        );
                      }
                      const r = row.__type === 'row' ? row : row; // fallback
                      return (
                        <TableRow key={idx}>
                          <TableCell>{r.tarih || '-'}</TableCell>
                          <TableCell>{r.satisBaslangic || '-'}</TableCell>
                          <TableCell>{r.satisBitis || '-'}</TableCell>
                          <TableCell>{r.plaka || '-'}</TableCell>
                          <TableCell>{(r.litre ?? 0).toFixed(2)}L</TableCell>
                          <TableCell>{(r.tutar ?? 0).toFixed(2)}₺</TableCell>
                          <TableCell>{r.istasyonAdi || '-'}</TableCell>
                          <TableCell>{r.filoAdi || '-'}</TableCell>
                        </TableRow>
                      );
                    })}
                  </TableBody>
                </Table>
              </TableContainer>

              {tablePagination && (
                <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mt: 2 }}>
                  <Typography variant="body2">
                    Toplam {tablePagination.totalCount} kayıt, {tablePagination.currentPage}/{tablePagination.totalPages} sayfa
                  </Typography>
                  <Box sx={{ display: 'flex', gap: 1 }}>
                    <Button size="small" onClick={() => loadLatestTable(1, currentFileName)} disabled={tablePagination.currentPage === 1}>{'<<'}</Button>
                    <Button size="small" onClick={() => loadLatestTable((tablePagination.currentPage - 1) as number, currentFileName)} disabled={tablePagination.currentPage === 1}>{'<'}</Button>
                    <Button size="small" onClick={() => loadLatestTable((tablePagination.currentPage + 1) as number, currentFileName)} disabled={tablePagination.currentPage === tablePagination.totalPages}>{'>'}</Button>
                    <Button size="small" onClick={() => loadLatestTable(tablePagination.totalPages, currentFileName)} disabled={tablePagination.currentPage === tablePagination.totalPages}>{'>>'}</Button>
                  </Box>
                </Box>
              )}
            </CardContent>
          </Card>
        )}

        {showFileContent && fileContent && (
          <Card sx={{ mt: 3 }}>
            <CardHeader 
              title={`Dosya İçeriği: ${fileContent.fileName}`}
              subheader={`Boyut: ${formatFileSize(fileContent.fileSize)} | Son Değişiklik: ${new Date(fileContent.lastModified).toLocaleString('tr-TR')}`}
            />
            <CardContent>
              {fileContent.contentType === 'csv' ? (
                <TableContainer component={Paper} sx={{ maxHeight: 400 }}>
                  <Table stickyHeader size="small">
                    <TableHead>
                      <TableRow>
                        {parseCSVContent(fileContent.content).headers.map((header: string, index: number) => (
                          <TableCell key={index} sx={{ fontWeight: 'bold' }}>
                            {header}
                          </TableCell>
                        ))}
                      </TableRow>
                    </TableHead>
                    <TableBody>
                      {parseCSVContent(fileContent.content).rows.slice(0, 50).map((row: any, rowIndex: number) => (
                        <TableRow key={rowIndex}>
                          {parseCSVContent(fileContent.content).headers.map((header: string, colIndex: number) => (
                            <TableCell key={colIndex}>
                              {row[header] || ''}
                            </TableCell>
                          ))}
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                </TableContainer>
              ) : fileContent.isExcel ? (
                <Box sx={{ textAlign: 'center', py: 4 }}>
                  <Typography variant="h6" color="primary" gutterBottom>
                    Excel Dosyası
                  </Typography>
                  <Typography variant="body1" color="text.secondary" sx={{ mb: 2 }}>
                    Bu bir Excel dosyasıdır. İçeriğini görüntülemek için dosyayı indirin.
                  </Typography>
                  <Button
                    variant="contained"
                    startIcon={<Download />}
                    onClick={() => handleDownloadFile(fileContent.fileName)}
                  >
                    Excel Dosyasını İndir
                  </Button>
                </Box>
              ) : (
                <Box sx={{ maxHeight: 400, overflow: 'auto' }}>
                  <Typography variant="body2" component="pre" sx={{ 
                    whiteSpace: 'pre-wrap', 
                    fontFamily: 'monospace',
                    fontSize: '0.875rem',
                    backgroundColor: '#f5f5f5',
                    padding: 2,
                    borderRadius: 1
                  }}>
                    {fileContent.content}
                  </Typography>
                </Box>
              )}
              {fileContent.contentType === 'csv' && parseCSVContent(fileContent.content).rows.length > 50 && (
                <Alert severity="info" sx={{ mt: 2 }}>
                  Sadece ilk 50 satır gösteriliyor. Tüm veriyi görmek için dosyayı indirin.
                </Alert>
              )}
            </CardContent>
          </Card>
        )}
      </Box>
    </LocalizationProvider>
  );
};

export default WebScraping; 