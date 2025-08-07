import React from 'react';
import { BrowserRouter as Router, Routes, Route, Link } from 'react-router-dom';
import { AppBar, Toolbar, Typography, Button, Container, Box } from '@mui/material';
import Dashboard from './components/Dashboard';
import DataTable from './components/DataTable';
import ExcelDataViewer from './components/ExcelDataViewer';
import DynamicAnalysis from './components/DynamicAnalysis';
import WebScraping from './components/WebScraping';
import './App.css';

function App() {
  return (
    <Router>
      <div className="App">
        <AppBar position="static">
          <Toolbar>
            <Typography variant="h6" component="div" sx={{ flexGrow: 1 }}>
              Yakıt Analiz Sistemi
            </Typography>
            <Button color="inherit" component={Link} to="/">
              Dashboard
            </Button>
            <Button color="inherit" component={Link} to="/data">
              Veri Tablosu
            </Button>
            <Button color="inherit" component={Link} to="/excel">
              Excel Görüntüleyici
            </Button>
            <Button color="inherit" component={Link} to="/dynamic-analysis">
              Dinamik Analiz
            </Button>
            <Button color="inherit" component={Link} to="/web-scraping">
              Web Scraping
            </Button>
          </Toolbar>
        </AppBar>

        <Container maxWidth="xl" sx={{ mt: 4 }}>
          <Routes>
            <Route path="/" element={<Dashboard />} />
            <Route path="/data" element={<DataTable />} />
            <Route path="/excel" element={<ExcelDataViewer />} />
            <Route path="/dynamic-analysis" element={<DynamicAnalysis />} />
            <Route path="/web-scraping" element={<WebScraping />} />
          </Routes>
        </Container>
      </div>
    </Router>
  );
}

export default App;
