import React, { useEffect, useState } from 'react';
import { Box, Button, Card, CardContent, CardHeader, Alert, CircularProgress, Paper, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from '@mui/material';
import { DatePicker } from '@mui/x-date-pickers/DatePicker';
import { LocalizationProvider } from '@mui/x-date-pickers/LocalizationProvider';
import { AdapterDateFns } from '@mui/x-date-pickers/AdapterDateFns';
import { tr } from 'date-fns/locale';
import Download from '@mui/icons-material/Download';
import { analysisService } from '../services/api';

const MukerrerReport: React.FC = () => {
  const [startDate, setStartDate] = useState<Date | null>(new Date());
  const [endDate, setEndDate] = useState<Date | null>(new Date());
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const [fileName, setFileName] = useState<string | null>(null);
  const [tableData, setTableData] = useState<any[]>([]);
  const [pagination, setPagination] = useState<{ currentPage: number; pageSize: number; totalCount: number; totalPages: number } | null>(null);
  const [showTable, setShowTable] = useState(false);
  const [history, setHistory] = useState<Array<{fileName: string; startDate: string; endDate: string; createdAt: string}>>([]);

  const toDateOnly = (d: Date) => {
    const y = d.getFullYear();
    const m = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${y}-${m}-${day}`;
  };

  // Load last 5 analyses from session storage (clear when tab closes)
  useEffect(() => {
    try {
      const raw = sessionStorage.getItem('analysisHistoryMukerrer');
      if (raw) setHistory(JSON.parse(raw));
    } catch {}
  }, []);

  const pushHistory = (entry: {fileName: string; startDate: string; endDate: string}) => {
    const newItem = { ...entry, createdAt: new Date().toISOString() };
    const next = [newItem, ...history].slice(0, 5);
    setHistory(next);
    try { sessionStorage.setItem('analysisHistoryMukerrer', JSON.stringify(next)); } catch {}
  };

  const runAnalysis = async () => {
    if (!startDate || !endDate) { setError('Lütfen başlangıç ve bitiş tarihlerini seçin'); return; }
    if (startDate >= endDate) { setError('Başlangıç tarihi bitiş tarihinden önce olmalıdır'); return; }
    setLoading(true); setError(null); setSuccess(null); setShowTable(false);
    try {
      const res = await analysisService.runMukerrerAnalysis(toDateOnly(startDate), toDateOnly(endDate));
      if (res.success) {
        setSuccess(res.message);
        setFileName(res.fileName || null);
        if (res.fileName) pushHistory({ fileName: res.fileName, startDate: toDateOnly(startDate), endDate: toDateOnly(endDate) });
      } else {
        setError(res.message || res.error || 'Mükerrer raporu başarısız');
      }
    } catch (e: any) {
      setError(e.response?.data?.message || 'Mükerrer raporu sırasında hata');
    } finally { setLoading(false); }
  };

  const runCombined = async () => {
    if (!startDate || !endDate) { setError('Lütfen başlangıç ve bitiş tarihlerini seçin'); return; }
    if (startDate >= endDate) { setError('Başlangıç tarihi bitiş tarihinden önce olmalıdır'); return; }
    setLoading(true); setError(null); setSuccess(null);
    try {
      const res = await analysisService.runCombinedAnalysis(toDateOnly(startDate), toDateOnly(endDate));
      if (res.success) {
        setSuccess(res.message);
        setFileName(res.fileName || null);
        if (res.fileName) pushHistory({ fileName: res.fileName, startDate: toDateOnly(startDate), endDate: toDateOnly(endDate) });
      } else {
        setError(res.message || res.error || 'Kombine analiz başarısız');
      }
    } catch (e: any) {
      setError(e.response?.data?.message || 'Kombine analiz sırasında hata');
    } finally { setLoading(false); }
  };

  const loadTable = async (page: number = 1, preferredFile?: string) => {
    try {
      const res = await analysisService.getLatestMukerrerData(page, 20, preferredFile || fileName || undefined);
      if (res.success) {
        setTableData(res.data);
        setPagination(res.pagination);
        setShowTable(true);
      }
    } catch {
      setError('Tablo verileri yüklenirken hata');
    }
  };

  const handleDownload = async () => {
    try {
      if (!fileName) { setError('Önce analiz çalıştırın'); return; }
      const blob = await analysisService.downloadScrapedFile(fileName);
      const url = window.URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url; a.download = fileName; document.body.appendChild(a); a.click(); window.URL.revokeObjectURL(url); document.body.removeChild(a);
    } catch { setError('Excel dosyası indirilirken hata'); }
  };

  return (
    <LocalizationProvider dateAdapter={AdapterDateFns} adapterLocale={tr}>
      <Box sx={{ p: 3 }}>
        <Box sx={{ display: 'flex', justifyContent: 'center', mb: 1 }}>
          <Box sx={{ px: 3, py: 1.25, borderRadius: 3, color: '#fff', background: 'linear-gradient(90deg, #2563eb 0%, #7c3aed 100%)', boxShadow: '0 10px 30px rgba(31,38,135,.25)', border: '1px solid rgba(255,255,255,.15)', backdropFilter: 'blur(6px)' }}>
            <Typography variant="h4" gutterBottom={false} sx={{ m: 0, fontWeight: 800, letterSpacing: 0.6 }}>Araç Mükerrer Raporu</Typography>
          </Box>
        </Box>

        <Card sx={{ mb: 3, borderRadius: 3, boxShadow: '0 10px 30px rgba(31,38,135,.15)' }}>
          <CardHeader title="Analiz Parametreleri" sx={{ pb: 0 }} />
          <CardContent>
            <Box sx={{ display: 'flex', gap: 2, mb: 2 }}>
              <DatePicker label="Başlangıç Tarihi" value={startDate} onChange={(v) => setStartDate(v)} slotProps={{ textField: { fullWidth: true } }} />
              <DatePicker label="Bitiş Tarihi" value={endDate} onChange={(v) => setEndDate(v)} slotProps={{ textField: { fullWidth: true } }} />
            </Box>

            <Box sx={{ display: 'flex', gap: 2, flexDirection: { xs: 'column', sm: 'row' } }}>
              <Button
                variant="contained"
                onClick={runCombined}
                disabled={loading}
                startIcon={loading ? <CircularProgress size={20} /> : <Download />}
                fullWidth
                sx={{
                  background: 'linear-gradient(90deg,#2563eb 0%, #7c3aed 100%)',
                  color: '#fff',
                  fontWeight: 700,
                  letterSpacing: 0.4,
                  '&:hover': { opacity: 0.9, background: 'linear-gradient(90deg,#2563eb 0%, #7c3aed 100%)' }
                }}
              >
                {loading ? 'Analiz Çalışıyor...' : 'Analiz Et'}
              </Button>
              {fileName && (
                <>
                  <Button variant="outlined" onClick={() => loadTable(1, fileName)}>Tabloda Gör</Button>
                   <Button variant="contained" color="success" onClick={handleDownload}>Excel İndir</Button>
                </>
              )}
            </Box>

            {error && <Alert severity="error" sx={{ mt: 2 }}>{error}</Alert>}
            {success && <Alert severity="success" sx={{ mt: 2 }}>{success}</Alert>}
          </CardContent>
        </Card>

        {history.length > 0 && (
          <Card sx={{ mt: 3 }}>
            <CardHeader title="Son 5 Mükerrer Analizi" />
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
                          <Button size="small" onClick={() => loadTable(1, h.fileName)}>Tabloda Gör</Button>
                          <Button size="small" onClick={async () => {
                            try {
                              const blob = await analysisService.downloadScrapedFile(h.fileName);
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
          <Card>
            <CardHeader title="Mükerrer Veriler" subheader={`${toDateOnly(startDate || new Date())} → ${toDateOnly(endDate || new Date())}`} />
            <CardContent>
              <TableContainer component={Paper} sx={{ maxHeight: 420 }}>
                <Table stickyHeader size="small">
                  <TableHead>
                    <TableRow>
                      {Object.keys(tableData[0] || { Tarih: '', Plaka: '', Litre: '' }).map((h) => (
                        <TableCell key={h}>{h}</TableCell>
                      ))}
                    </TableRow>
                  </TableHead>
                  <TableBody>
                    {tableData.map((row, idx) => (
                      <TableRow key={idx}>
                        {Object.keys(tableData[0] || {}).map((h) => (
                          <TableCell key={h}>{row[h]}</TableCell>
                        ))}
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </TableContainer>

              {pagination && (
                <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mt: 2 }}>
                  <Typography variant="body2">Toplam {pagination.totalCount} kayıt, {pagination.currentPage}/{pagination.totalPages} sayfa</Typography>
                  <Box sx={{ display: 'flex', gap: 1 }}>
                    <Button size="small" onClick={() => loadTable(1, fileName || undefined)} disabled={pagination.currentPage === 1}>{'<<'}</Button>
                    <Button size="small" onClick={() => loadTable((pagination.currentPage - 1) as number, fileName || undefined)} disabled={pagination.currentPage === 1}>{'<'}</Button>
                    <Button size="small" onClick={() => loadTable((pagination.currentPage + 1) as number, fileName || undefined)} disabled={pagination.currentPage === pagination.totalPages}>{'>'}</Button>
                    <Button size="small" onClick={() => loadTable(pagination.totalPages, fileName || undefined)} disabled={pagination.currentPage === pagination.totalPages}>{'>>'}</Button>
                  </Box>
                </Box>
              )}
            </CardContent>
          </Card>
        )}

      </Box>
    </LocalizationProvider>
  );
};

export default MukerrerReport;


