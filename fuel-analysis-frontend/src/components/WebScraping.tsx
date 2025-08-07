import React, { useState, useEffect } from 'react';
import { 
  Button, 
  Card, 
  CardContent, 
  CardHeader, 
  TextField, 
  Typography, 
  Box, 
  Alert, 
  CircularProgress, 
  Paper,
  Chip,
  List,
  ListItem,
  ListItemText,
  Divider,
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
import { Download, Refresh, CheckCircle, Error, Visibility } from '@mui/icons-material';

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

  useEffect(() => {
    loadStatus();
    // Her 5 saniyede bir status kontrol et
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

  const handleWebScraping = async () => {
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
    setSuccess(null);

    try {
      const response = await analysisService.runWebScraping(
        startDate.toISOString(),
        endDate.toISOString()
      );

      if (response.success) {
        setSuccess(response.message);
        await loadStatus(); // Status'u güncelle
      } else {
        setError(response.message || 'Web scraping sırasında hata oluştu');
      }
    } catch (err: any) {
      console.error('API Error:', err);
      setError(err.response?.data?.message || 'Bağlantı hatası oluştu');
    } finally {
      setLoading(false);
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

  const handleViewFileContent = async (fileName: string) => {
    setLoadingFileContent(true);
    setFileContent(null);
    setShowFileContent(false);
    try {
      // Sadece dosya adını al (tam yol değil)
      const justFileName = fileName.split('\\').pop()?.split('/').pop() || fileName;
      const content = await analysisService.getScrapedFileContent(justFileName);
      setFileContent(content);
      setShowFileContent(true);
    } catch (err: any) {
      setError('Dosya içeriği yüklenirken hata oluştu');
    } finally {
      setLoadingFileContent(false);
    }
  };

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

  const formatDateTime = (dateTimeString: string | null) => {
    if (!dateTimeString) return 'Hiç çalıştırılmamış';
    
    try {
      const date = new Date(dateTimeString);
      return date.toLocaleString('tr-TR');
    } catch {
      return dateTimeString;
    }
  };

  return (
    <LocalizationProvider dateAdapter={AdapterDateFns} adapterLocale={tr}>
      <Box sx={{ p: 3 }}>
        <Typography variant="h4" gutterBottom>
          Web Scraping - Filo Satış Raporu
        </Typography>
        
        <Card sx={{ mb: 3 }}>
          <CardHeader title="Web Scraping Parametreleri" />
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
              onClick={handleWebScraping}
              disabled={loading || (status?.isRunning ?? false)}
              startIcon={loading ? <CircularProgress size={20} /> : <Refresh />}
              fullWidth
              sx={{ mb: 2 }}
            >
              {loading ? 'Web Scraping Çalışıyor...' : 'Web Scraping Başlat'}
            </Button>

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
          </CardContent>
        </Card>

        <Card>
          <CardHeader 
            title="Web Scraping Durumu" 
            action={
              <Button
                startIcon={<Refresh />}
                onClick={loadStatus}
                disabled={loading}
              >
                Yenile
              </Button>
            }
          />
          <CardContent>
            {status && (
              <Box>
                <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, mb: 2 }}>
                  <Typography variant="h6">Durum:</Typography>
                  {status.isRunning ? (
                    <Chip 
                      icon={<CircularProgress size={16} />} 
                      label="Çalışıyor" 
                      color="warning" 
                    />
                  ) : status.error ? (
                    <Chip 
                      icon={<Error />} 
                      label="Hata" 
                      color="error" 
                    />
                  ) : (
                    <Chip 
                      icon={<CheckCircle />} 
                      label="Hazır" 
                      color="success" 
                    />
                  )}
                </Box>

                <List>
                  <ListItem>
                    <ListItemText
                      primary="Son Çalıştırma Zamanı"
                      secondary={formatDateTime(status.lastScrapingTime)}
                    />
                  </ListItem>
                  
                  <Divider />
                  
                  <ListItem>
                    <ListItemText
                      primary="Son İndirilen Dosya"
                      secondary={status.lastScrapedFile || 'Dosya yok'}
                    />
                    {status.lastScrapedFile && (
                      <Box sx={{ display: 'flex', gap: 1 }}>
                        <Button
                          startIcon={<Visibility />}
                          onClick={() => handleViewFileContent(status.lastScrapedFile!)}
                          variant="outlined"
                          size="small"
                          disabled={loadingFileContent}
                        >
                          {loadingFileContent ? 'Yükleniyor...' : 'Görüntüle'}
                        </Button>
                        <Button
                          startIcon={<Download />}
                          onClick={() => handleDownloadFile(status.lastScrapedFile!)}
                          variant="outlined"
                          size="small"
                        >
                          İndir
                        </Button>
                      </Box>
                    )}
                  </ListItem>
                  
                  {status.error && (
                    <>
                      <Divider />
                      <ListItem>
                        <ListItemText
                          primary="Son Hata"
                          secondary={status.error}
                          secondaryTypographyProps={{ color: 'error' }}
                        />
                      </ListItem>
                    </>
                  )}
                </List>
              </Box>
            )}

            {!status && (
              <Box sx={{ display: 'flex', justifyContent: 'center', py: 2 }}>
                <CircularProgress />
              </Box>
            )}
          </CardContent>
        </Card>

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