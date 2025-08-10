import React, { useState } from 'react';
import { Button, Card, CardContent, CardHeader, TextField, Typography, Box, Alert, CircularProgress, Paper } from '@mui/material';
import { DatePicker } from '@mui/x-date-pickers/DatePicker';
import { LocalizationProvider } from '@mui/x-date-pickers/LocalizationProvider';
import { AdapterDateFns } from '@mui/x-date-pickers/AdapterDateFns';
import { tr } from 'date-fns/locale';
import { api } from '../services/api';

interface AnalysisResult {
  success: boolean;
  start_date: string;
  end_date: string;
  total_records: number;
  filtered_records: number;
  small_fills_count: number;
  suspicious_vehicles: number;
  output_file: string;
  daily_stats: Array<{
    Tarih: string;
    'Doldurum Sayısı': number;
    'Toplam Litre': number;
    'Ortalama Litre': number;
  }>;
  suspicious_cases: Array<{
    Plaka: string;
    'Toplam Doldurum': number;
    'Toplam Litre': number;
    'Ortalama Litre': number;
    'İlk Tarih': string;
    'Son Tarih': string;
    'Şüpheli Nedenler': string[];
    'En Küçük Doldurum': number;
    'En Büyük Doldurum': number;
  }>;
}

const DynamicAnalysis: React.FC = () => {
  const [startDate, setStartDate] = useState<Date | null>(new Date());
  const [endDate, setEndDate] = useState<Date | null>(new Date());
  const [loading, setLoading] = useState(false);
  const [result, setResult] = useState<AnalysisResult | null>(null);
  const [error, setError] = useState<string | null>(null);

  const handleAnalysis = async () => {
    if (!startDate || !endDate) {
      setError('Lütfen başlangıç ve bitiş tarihlerini seçin');
      return;
    }

    if (startDate >= endDate) {
      setError('Başlangıç tarihi bitiş tarihinden önce olmalıdır');
      return;
    }

    setLoading(true);
    setError(null);
    setResult(null);

    try {
      const response = await api.post('/analysis/run-dynamic-analysis', {
        startDate: startDate.toISOString(),
        endDate: endDate.toISOString()
      });

      if (response.data.success) {
        setResult(response.data.result as AnalysisResult);
      } else {
        setError(response.data.message || 'Analiz sırasında hata oluştu');
      }
    } catch (err: any) {
      console.error('API Error:', err);
      setError(err.response?.data?.message || 'Bağlantı hatası oluştu');
    } finally {
      setLoading(false);
    }
  };

  return (
    <LocalizationProvider dateAdapter={AdapterDateFns} adapterLocale={tr}>
      <Box sx={{ p: 3 }}>
        <Typography variant="h4" gutterBottom>
          0-10L Dinamik Analiz
        </Typography>
        
        <Card sx={{ mb: 3 }}>
          <CardHeader title="Analiz Parametreleri" />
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
            
            <Button
              variant="contained"
              onClick={handleAnalysis}
              disabled={loading || !startDate || !endDate}
              sx={{ minWidth: 200 }}
            >
              {loading ? <CircularProgress size={24} /> : 'Analizi Başlat'}
            </Button>
          </CardContent>
        </Card>

        {error && (
          <Alert severity="error" sx={{ mb: 3 }}>
            {error}
          </Alert>
        )}

        {result && (
          <Box>
            <Card sx={{ mb: 3 }}>
              <CardHeader title="Analiz Özeti" />
              <CardContent>
                <Box sx={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: 2 }}>
                  <Paper sx={{ p: 2, textAlign: 'center' }}>
                    <Typography variant="h6" color="primary">
                      {result.total_records}
                    </Typography>
                    <Typography variant="body2">Toplam Kayıt</Typography>
                  </Paper>
                  <Paper sx={{ p: 2, textAlign: 'center' }}>
                    <Typography variant="h6" color="primary">
                      {result.filtered_records}
                    </Typography>
                    <Typography variant="body2">Filtrelenmiş Kayıt</Typography>
                  </Paper>
                  <Paper sx={{ p: 2, textAlign: 'center' }}>
                    <Typography variant="h6" color="error">
                      {result.small_fills_count}
                    </Typography>
                    <Typography variant="body2">0-10L Doldurum</Typography>
                  </Paper>
                  <Paper sx={{ p: 2, textAlign: 'center' }}>
                    <Typography variant="h6" color="warning.main">
                      {result.suspicious_vehicles}
                    </Typography>
                    <Typography variant="body2">Şüpheli Araç</Typography>
                  </Paper>
                </Box>
              </CardContent>
            </Card>

            <Card sx={{ mb: 3 }}>
              <CardHeader title="Günlük İstatistikler" />
              <CardContent>
                <Box sx={{ overflowX: 'auto' }}>
                  <table style={{ width: '100%', borderCollapse: 'collapse' }}>
                    <thead>
                      <tr style={{ backgroundColor: '#f5f5f5' }}>
                        <th style={{ padding: '8px', border: '1px solid #ddd' }}>Tarih</th>
                        <th style={{ padding: '8px', border: '1px solid #ddd' }}>Doldurum Sayısı</th>
                        <th style={{ padding: '8px', border: '1px solid #ddd' }}>Toplam Litre</th>
                        <th style={{ padding: '8px', border: '1px solid #ddd' }}>Ortalama Litre</th>
                      </tr>
                    </thead>
                    <tbody>
                      {result.daily_stats.map((stat, index) => (
                        <tr key={index}>
                          <td style={{ padding: '8px', border: '1px solid #ddd' }}>{stat.Tarih}</td>
                          <td style={{ padding: '8px', border: '1px solid #ddd' }}>{stat['Doldurum Sayısı']}</td>
                          <td style={{ padding: '8px', border: '1px solid #ddd' }}>{stat['Toplam Litre'].toFixed(2)}</td>
                          <td style={{ padding: '8px', border: '1px solid #ddd' }}>{stat['Ortalama Litre'].toFixed(2)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </Box>
              </CardContent>
            </Card>

            {result.suspicious_cases.length > 0 && (
              <Card>
                <CardHeader title="Şüpheli Araçlar" />
                <CardContent>
                  <Box sx={{ overflowX: 'auto' }}>
                    <table style={{ width: '100%', borderCollapse: 'collapse' }}>
                      <thead>
                        <tr style={{ backgroundColor: '#f5f5f5' }}>
                          <th style={{ padding: '8px', border: '1px solid #ddd' }}>Plaka</th>
                          <th style={{ padding: '8px', border: '1px solid #ddd' }}>Toplam Doldurum</th>
                          <th style={{ padding: '8px', border: '1px solid #ddd' }}>Toplam Litre</th>
                          <th style={{ padding: '8px', border: '1px solid #ddd' }}>Ortalama Litre</th>
                          <th style={{ padding: '8px', border: '1px solid #ddd' }}>Şüpheli Nedenler</th>
                        </tr>
                      </thead>
                      <tbody>
                        {result.suspicious_cases.map((vehicle, index) => (
                          <tr key={index}>
                            <td style={{ padding: '8px', border: '1px solid #ddd' }}>{vehicle.Plaka}</td>
                            <td style={{ padding: '8px', border: '1px solid #ddd' }}>{vehicle['Toplam Doldurum']}</td>
                            <td style={{ padding: '8px', border: '1px solid #ddd' }}>{vehicle['Toplam Litre'].toFixed(2)}</td>
                            <td style={{ padding: '8px', border: '1px solid #ddd' }}>{vehicle['Ortalama Litre'].toFixed(2)}</td>
                            <td style={{ padding: '8px', border: '1px solid #ddd' }}>
                              {vehicle['Şüpheli Nedenler'].join(', ')}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </Box>
                </CardContent>
              </Card>
            )}
          </Box>
        )}
      </Box>
    </LocalizationProvider>
  );
};

export default DynamicAnalysis; 