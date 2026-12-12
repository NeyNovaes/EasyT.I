// EasyT.I - AliviaPC - gera as ilustrações do manual (docs\manual\img) com DADOS DE EXEMPLO.
// Abre a janela real do AliviaPC, preenche com uma oficina fictícia (Win7 com Synaptics e Mofksys),
// roda a pontuação real com as listas reais e captura cada aba com marcações numeradas.
// Nada é lido nem alterado na máquina: o diagnóstico é montado em memória.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using EasyTI.AliviaPC.Desfazer;
using EasyTI.AliviaPC.Diagnostico;
using EasyTI.AliviaPC.Nucleo;
using EasyTI.AliviaPC.Pontuacao;

static class Ilustracoes
{
    const BindingFlags Todos = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static Form form;
    static string saida;
    static string pastaTemp;
    /// <summary>Caminho neutro mostrado nas imagens no lugar da pasta temporária (que tem o nome do usuário).</summary>
    const string PastaNeutra = "C:\\EasyTI\\AliviaPC";
    static readonly DateTime Inicio = new DateTime(2026, 12, 11, 8, 2, 10);

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length < 3) { Console.WriteLine("Uso: Ilustracoes <pasta bin> <pasta img> <pasta temporaria>"); return 2; }
        string bin = Path.GetFullPath(args[0]);
        saida = Path.GetFullPath(args[1]);
        string temp = Path.GetFullPath(args[2]);
        pastaTemp = temp;
        Directory.CreateDirectory(saida);
        Directory.CreateDirectory(temp);

        // Ambiente isolado: nada vai para o desfazer.xml real nem para bin\logs
        Caminhos.PastaSaida = temp;
        Caminhos.PastaDados = Path.Combine(temp, "dados");
        Caminhos.ArquivoIocs = Path.Combine(bin, "iocs.txt");
        Caminhos.ArquivoPreservar = Path.Combine(bin, "preservar.txt");
        Log.Iniciar(Path.Combine(temp, "logs"));
        Configuracao.Atual = Configuracao.Padrao();
        Directory.CreateDirectory(Path.Combine(temp, "clientes"));
        string listaCliente = Path.Combine(temp, "clientes\\Auto Center Silva.txt");
        File.WriteAllText(listaCliente, "# Auto Center Silva\r\nC:\\AlinhaPro\\*   # AlinhaPro 3D (alinhador do cliente)\r\n", Encoding.UTF8);

        Application.EnableVisualStyles();
        Type tForm = typeof(Caminhos).Assembly.GetType("EasyTI.AliviaPC.UI.FormPrincipal");
        form = (Form)Activator.CreateInstance(tForm);
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(20, 20);
        form.Size = new Size(1150, 720);
        form.Show();
        Pausa();

        // ---------- 01: janela inicial ----------
        Capturar("01-janela-inicial.png", new object[] {
            Ctrl("btDiagnosticar"), Ctrl("btAplicar"), Ctrl("btDesfazerTudo"), Ctrl("btRelatorio"),
            Ctrl("nuAmostra"), Ctrl("cbCliente"), Ctrl("abas"), Ctrl("txLog") });

        // ---------- diagnóstico de exemplo ----------
        ComboBox cb = (ComboBox)Ctrl("cbCliente");
        cb.Text = "Auto Center Silva";
        ResultadoDiagnostico r = Exemplo();
        r.Cliente = "Auto Center Silva";
        ListaPadroes iocs = ListaPadroes.Carregar(Caminhos.ArquivoIocs);
        ListaPadroes preservar = ListaPadroes.Carregar(Caminhos.ArquivoPreservar);
        preservar.Acrescentar(listaCliente);
        new Pontuador(Configuracao.Atual, iocs, preservar).Avaliar(r);
        Diagnosticador.GerarAlertas(r);
        Definir("resultado", r);
        Chamar("MostrarResultado");
        ((ProgressBar)Ctrl("barra")).Value = 100;
        ((Label)Ctrl("lbStatus")).Text = "Diagnóstico concluído em 0 min 41 s. " + r.Alertas.Count + " alerta(s); 5 item(ns) de pontuação Alta pré-marcado(s).";
        TextBox log = (TextBox)Ctrl("txLog");
        log.Text = "08:02:51 Processos: 41 amostrados por 15 s.\r\n08:02:51 Desempenho durante a amostragem: " + r.Antes.Texto +
                   "\r\n08:02:58 Inicialização: 96 item(ns).\r\n08:03:01 Diagnóstico concluído em 0 min 41 s.\r\n08:03:01 Pontuação: 5 item(ns) Alto e 2 Médio (sem contar preservados e componentes do Windows).\r\n";

        TabControl abas = (TabControl)Ctrl("abas");
        abas.SelectedIndex = 0; Pausa();
        Capturar("02-diagnostico.png", new object[] { Ctrl("txResumo"), Ctrl("lvAlertas"), Botao("Abrir preservar.txt") });

        abas.SelectedIndex = 1; Pausa();
        DataGridView gp = (DataGridView)Ctrl("gProcessos");
        Capturar("03-suspeitos.png", new object[] { Coluna(gp, "Sel"), Coluna(gp, "Nivel"), Coluna(gp, "Assinatura"), Linha(gp, "AlinhaPro3D.exe"), Botao("Encerrar processo selecionado...") });
        // Mesma aba, só com as colunas que explicam a pontuação (a coluna Motivos fica à direita da grade)
        List<string> visiveis = new List<string>(new string[] { "Sel", "Pontos", "Nivel", "Nome", "Motivos" });
        foreach (DataGridViewColumn col in gp.Columns) if (!visiveis.Contains(col.Name)) col.Visible = false;
        Capturar("03b-motivos.png", new object[] { Coluna(gp, "Motivos"), Linha(gp, "Synaptics.exe") });
        foreach (DataGridViewColumn col in gp.Columns) col.Visible = true;

        abas.SelectedIndex = 2; Pausa();
        DataGridView gi = (DataGridView)Ctrl("gInicializacao");
        Capturar("04-inicializacao.png", new object[] { Coluna(gi, "Tipo"), Coluna(gi, "Comando"), Ctrl("ckIniWindows") });

        abas.SelectedIndex = 3; Pausa();
        Capturar("05-rede.png", new object[] { Ctrl("gRede"), Ctrl("txRede") });

        // ---------- ações de exemplo (só em memória, numa pasta de dados temporária) ----------
        Medicao depois = new Medicao();
        depois.Quando = Inicio.AddMinutes(4); depois.CpuPercent = 23.4; depois.RamUsadaPercent = 61.8; depois.RamLivre = 1609L * 1048576;
        RegistroDesfazer.Dados.MedicaoAntes = r.Antes;
        int n = 1;
        foreach (ProcessoInfo p in r.Processos)
            if (p.Nivel == Nivel.Alto && p.PodeAgir) RegistroDesfazer.Dados.Acoes.Add(AcaoExemplo(n++, "SuspenderProcesso", "Suspender " + p.Nome + " (PID " + p.Pid + ")", p.Caminho, "PROC|" + p.Pid + "|" + p.Inicio.Ticks));
        foreach (ItemInicializacao i in r.Inicializacao)
            if (i.Nivel == Nivel.Alto && i.PodeAgir)
                RegistroDesfazer.Dados.Acoes.Add(AcaoExemplo(n++, i.Tipo == TipoInicializacao.Servico ? "Servico" : "ValorRegistro",
                    i.Tipo == TipoInicializacao.Servico ? "Serviço para Manual e parado: " + i.Nome + " (" + i.Local + ")" : "Remover da inicialização: " + i.Nome + " (" + i.Local + ")",
                    i.Alvo, i.Chave));
        Definir("depois", depois);
        Chamar("PreencherProcessos"); Chamar("PreencherInicializacao"); Chamar("AtualizarAcoes"); Chamar("AtualizarBotoes");
        ((Label)Ctrl("lbStatus")).Text = "Concluído: " + (n - 1) + " ok, 0 falha(s), 0 ignorado(s).  Depois: " + depois.Texto;
        abas.SelectedIndex = 4; Pausa();
        Capturar("06-acoes.png", new object[] { Coluna((DataGridView)Ctrl("gAcoes"), "Estado"), Botao("Desfazer selecionados"), Ctrl("btDesfazerTudo") });

        abas.SelectedIndex = 1; Pausa();
        List<string> comAcao = new List<string>(new string[] { "Sel", "Pontos", "Nivel", "Pid", "Nome", "Assinatura", "Caminho", "Acao" });
        foreach (DataGridViewColumn col in gp.Columns) if (!comAcao.Contains(col.Name)) col.Visible = false;
        Capturar("07-suspeitos-depois.png", new object[] { Coluna(gp, "Acao") });
        foreach (DataGridViewColumn col in gp.Columns) col.Visible = true;

        // ---------- relatório ----------
        form.GetType().GetMethod("AoGerarRelatorio", Todos).Invoke(form, new object[] { null, EventArgs.Empty });
        TextBox txr = (TextBox)Ctrl("txRelatorio");
        txr.SelectionStart = 0; txr.SelectionLength = 0;
        Ctrl("btDiagnosticar").Focus();
        Pausa();
        Capturar("08-relatorio.png", new object[] { Ctrl("txRelatorio"), Botao("Abrir relatório HTML") });
        string html = (string)form.GetType().GetField("ultimoHtml", Todos).GetValue(form);
        // O HTML de exemplo também não pode mostrar a pasta temporária do usuário
        File.WriteAllText(html, File.ReadAllText(html).Replace(temp, PastaNeutra), new UTF8Encoding(true));
        File.WriteAllText(Path.Combine(temp, "relatorio_html.txt"), html);

        // ---------- recorte: barra de cima com o cliente ----------
        Recortar("02-diagnostico.png", "09-barra-cliente.png", Unir(Ctrl("btDiagnosticar"), Botao("Lista do cliente...")), 8);

        form.Hide();
        form.Dispose();
        Console.WriteLine("Ilustrações geradas em " + saida);
        Console.WriteLine("Relatório HTML: " + html);
        return 0;
    }

    // ================================================================ dados de exemplo

    static InfoArquivo Arq(string caminho, EstadoAssinatura a, string empresa, string assinante)
    {
        InfoArquivo i = new InfoArquivo();
        i.Caminho = caminho; i.Existe = true; i.Assinatura = a; i.Empresa = empresa; i.Descricao = empresa.Length > 0 ? empresa : "";
        i.Assinante = assinante; i.Tamanho = 1048576; i.Sha256 = "";
        i.CodigoAssinatura = a == EstadoAssinatura.Valida ? "0x00000000" : a == EstadoAssinatura.SemAssinatura ? "0x800B0100" : "0x800B0109";
        if (assinante == "Catálogo do Windows") i.PorCatalogo = true;
        return i;
    }

    static ProcessoInfo Proc(int pid, string nome, InfoArquivo a, double cpu, double fracao, long ramMB, string pai, int paiPid)
    {
        ProcessoInfo p = new ProcessoInfo();
        p.Pid = pid; p.Nome = nome; p.Arquivo = a; p.Caminho = a != null ? a.Caminho : "";
        p.LinhaComando = a != null ? "\"" + a.Caminho + "\"" : "";
        p.CpuMedia = cpu; p.CpuMaxima = cpu * 1.3; p.FracaoCpuAlta = fracao; p.RamBytes = ramMB * 1048576; p.IoBytesPeriodo = (long)(cpu * 2 * 1048576);
        p.PaiNome = pai; p.PaiPid = paiPid; p.Inicio = Inicio.AddMinutes(-pid % 97);
        return p;
    }

    static ItemInicializacao Ini(TipoInicializacao t, string nome, string local, string comando, InfoArquivo a, string estado)
    {
        ItemInicializacao i = new ItemInicializacao();
        i.Tipo = t; i.Nome = nome; i.Local = local; i.Comando = comando; i.Arquivo = a;
        i.Alvo = a != null ? a.Caminho : ""; i.AlvoExiste = a != null; i.Estado = estado;
        i.Chave = t + "|" + local + "|" + nome;
        if (t == TipoInicializacao.Registro) { i.RaizRegistro = "HKU"; i.NomeValor = nome; }
        if (t == TipoInicializacao.Tarefa) i.Detalhe = "Gatilhos: ao fazer logon";
        return i;
    }

    static ResultadoDiagnostico Exemplo()
    {
        ResultadoDiagnostico r = new ResultadoDiagnostico();
        r.Inicio = Inicio; r.Fim = Inicio.AddSeconds(41);
        InfoSistema s = r.Sistema;
        s.Computador = "OFICINA-ALINHA01"; s.Usuario = "OFICINA-ALINHA01\\Oficina";
        s.Windows = "Microsoft Windows 7 Professional"; s.ServicePack = "Service Pack 1"; s.Versao = "6.1.7601 (build 7601)";
        s.VersaoMaior = 6; s.VersaoMenor = 1; s.Arquitetura = "64 bits";
        s.Cpu = "Intel(R) Core(TM) i3-3220 CPU @ 3.30GHz"; s.Nucleos = 4;
        s.RamTotal = 4096L * 1048576; s.RamLivre = 492L * 1048576;
        s.UltimoBoot = Inicio.AddDays(-23).AddHours(-4); s.Uptime = Inicio - s.UltimoBoot;
        s.PastaTempUsuario = "C:\\Users\\Oficina\\AppData\\Local\\Temp";
        s.TamanhoTempUsuario = 2900L * 1048576; s.TamanhoTempWindows = 410L * 1048576;
        InfoUnidade c = new InfoUnidade(); c.Letra = "C:"; c.Formato = "NTFS"; c.Total = 465L * 1073741824; c.Livre = 14L * 1073741824;
        s.Unidades.Add(c);
        InfoDisco d = new InfoDisco(); d.Modelo = "ST500DM002-1BD142 ATA Device"; d.Tipo = "HD"; d.Interface = "SATA"; d.Tamanho = c.Total; d.Smart = "OK"; d.Saude = "";
        r.Discos.Add(d);
        InfoAntivirus av1 = new InfoAntivirus(); av1.Nome = "Avast Free Antivirus"; av1.Ativo = true; av1.Estado = "ativo (0x041000)";
        InfoAntivirus av2 = new InfoAntivirus(); av2.Nome = "Microsoft Security Essentials"; av2.Ativo = true; av2.Estado = "ativo (0x061100)";
        r.Antivirus.Add(av1); r.Antivirus.Add(av2);
        r.Antes = new Medicao(); r.Antes.Quando = Inicio; r.Antes.CpuPercent = 86.7; r.Antes.RamUsadaPercent = 88.0; r.Antes.RamLivre = s.RamLivre;
        r.Dns.Add("Realtek PCIe GBE Family Controller: 192.168.0.1 (DHCP)");
        r.ArquivoHosts = "C:\\Windows\\System32\\drivers\\etc\\hosts";
        r.IocsEmDisco.Add("Pasta: C:\\ProgramData\\Synaptics");

        EstadoAssinatura V = EstadoAssinatura.Valida, S = EstadoAssinatura.SemAssinatura, N = EstadoAssinatura.NaoVerificavel;
        InfoArquivo syn = Arq("C:\\ProgramData\\Synaptics\\Synaptics.exe", S, "Synaptics", ""); syn.Oculto = true;
        InfoArquivo resSvc = Arq("C:\\Windows\\Resources\\svchost.exe", S, "", "");
        InfoArquivo resExp = Arq("C:\\Windows\\Resources\\explorer.exe", S, "", "");
        InfoArquivo alinha = Arq("C:\\AlinhaPro\\AlinhaPro3D.exe", S, "AlinhaPro Sistemas", "");
        InfoArquivo monitor = Arq("C:\\AlinhaPro\\Monitor.exe", S, "AlinhaPro Sistemas", "");
        InfoArquivo hasp = Arq("C:\\Program Files (x86)\\Common Files\\Aladdin Shared\\HASP\\hasplms.exe", V, "SafeNet Inc.", "SafeNet, Inc.");
        InfoArquivo anydesk = Arq("C:\\Users\\Oficina\\Downloads\\AnyDesk.exe", V, "AnyDesk Software GmbH", "AnyDesk Software GmbH");
        InfoArquivo atual = Arq("C:\\Users\\Oficina\\AppData\\Roaming\\AtualizaFacil\\atualizador.exe", N, "Atualiza Fácil Ltda", "Atualiza Facil Ltda");
        InfoArquivo chrome = Arq("C:\\Program Files (x86)\\Google\\Chrome\\Application\\chrome.exe", V, "Google LLC", "Google LLC");
        InfoArquivo avast = Arq("C:\\Program Files\\AVAST Software\\Avast\\AvastSvc.exe", V, "AVAST Software", "AVAST Software s.r.o.");
        InfoArquivo mse = Arq("C:\\Program Files\\Microsoft Security Client\\MsMpEng.exe", V, "Microsoft Corporation", "Microsoft Corporation");
        InfoArquivo csrss = Arq("C:\\Windows\\System32\\csrss.exe", V, "Microsoft Corporation", "Catálogo do Windows");
        InfoArquivo svc = Arq("C:\\Windows\\System32\\svchost.exe", V, "Microsoft Corporation", "Catálogo do Windows");
        InfoArquivo exp = Arq("C:\\Windows\\explorer.exe", V, "Microsoft Corporation", "Catálogo do Windows");
        InfoArquivo vbs = Arq("C:\\Users\\Oficina\\AppData\\Roaming\\Microsoft\\Windows\\Start Menu\\Programs\\Startup\\atualizar.vbs", S, "", "");
        InfoArquivo gupd = Arq("C:\\Program Files (x86)\\Google\\Update\\GoogleUpdate.exe", V, "Google LLC", "Google LLC");

        ProcessoInfo sys = Proc(4, "System", null, 1.2, 0, 1, "", 0);
        r.Processos.Add(sys);
        r.Processos.Add(Proc(412, "csrss.exe", csrss, 0.4, 0, 6, "", 0));
        r.Processos.Add(Proc(808, "svchost.exe", svc, 1.1, 0, 38, "services.exe", 560));
        r.Processos.Add(Proc(1932, "explorer.exe", exp, 0.8, 0, 64, "", 0));
        ProcessoInfo pSyn = Proc(2216, "Synaptics.exe", syn, 2.4, 0, 21, "explorer.exe", 1932);
        pSyn.ConexoesExternas.Add("203.0.113.45:80"); pSyn.Conexoes = 1;
        r.Processos.Add(pSyn);
        ProcessoInfo pMin = Proc(2604, "svchost.exe", resSvc, 41.3, 0.93, 212, "services.exe", 560);
        pMin.ConexoesExternas.Add("203.0.113.99:3333"); pMin.Conexoes = 1;
        r.Processos.Add(pMin);
        r.Processos.Add(Proc(2640, "explorer.exe", resExp, 0.6, 0, 18, "svchost.exe", 2604));
        r.Processos.Add(Proc(3020, "AlinhaPro3D.exe", alinha, 3.1, 0, 148, "explorer.exe", 1932));
        r.Processos.Add(Proc(1288, "hasplms.exe", hasp, 0.1, 0, 9, "services.exe", 560));
        ProcessoInfo pAny = Proc(3412, "AnyDesk.exe", anydesk, 4.2, 0.1, 34, "explorer.exe", 1932);
        pAny.ConexoesExternas.Add("198.51.100.77:443");
        r.Processos.Add(pAny);
        r.Processos.Add(Proc(3550, "atualizador.exe", atual, 0.3, 0, 27, "explorer.exe", 1932));
        r.Processos.Add(Proc(3712, "chrome.exe", chrome, 6.8, 0.2, 310, "explorer.exe", 1932));
        r.Processos.Add(Proc(1104, "AvastSvc.exe", avast, 9.4, 0.4, 186, "services.exe", 560));
        r.Processos.Add(Proc(1180, "MsMpEng.exe", mse, 12.7, 0.5, 141, "services.exe", 560));

        string hkcu = "HKCU [OFICINA-ALINHA01\\Oficina]\\Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        r.Inicializacao.Add(Ini(TipoInicializacao.Registro, "Synaptics Pointing Device Driver", hkcu, "C:\\ProgramData\\Synaptics\\Synaptics.exe", syn, "Ativo"));
        r.Inicializacao.Add(Ini(TipoInicializacao.Registro, "AlinhaPro Monitor", "HKLM\\Software\\Wow6432Node\\Microsoft\\Windows\\CurrentVersion\\Run", "\"C:\\AlinhaPro\\Monitor.exe\" /bandeja", monitor, "Ativo"));
        r.Inicializacao.Add(Ini(TipoInicializacao.Registro, "AvastUI.exe", "HKLM\\Software\\Microsoft\\Windows\\CurrentVersion\\Run", "\"C:\\Program Files\\AVAST Software\\Avast\\AvastUI.exe\" /nogui", avast, "Ativo"));
        r.Inicializacao.Add(Ini(TipoInicializacao.Pasta, "atualizar.vbs", "C:\\Users\\Oficina\\AppData\\Roaming\\Microsoft\\Windows\\Start Menu\\Programs\\Startup", vbs.Caminho, vbs, "Ativo"));
        ItemInicializacao svRes = Ini(TipoInicializacao.Servico, "WinResSvc", "Windows Resource Service", "C:\\Windows\\Resources\\svchost.exe -k res", resSvc, "Em execução, automático");
        svRes.ModoInicio = "Auto"; svRes.EstadoServico = "Running";
        r.Inicializacao.Add(svRes);
        ItemInicializacao svHasp = Ini(TipoInicializacao.Servico, "hasplms", "Sentinel LDK License Manager", "\"" + hasp.Caminho + "\" -run", hasp, "Em execução, automático");
        r.Inicializacao.Add(svHasp);
        r.Inicializacao.Add(Ini(TipoInicializacao.Servico, "AnyDesk", "AnyDesk Service", "\"C:\\Program Files (x86)\\AnyDesk\\AnyDesk.exe\" --service", anydesk, "Em execução, automático"));
        r.Inicializacao.Add(Ini(TipoInicializacao.Tarefa, "\\Atualizador Facil", "Agendador de Tarefas", "\"" + atual.Caminho + "\" /silencioso", atual, "Habilitada"));
        r.Inicializacao.Add(Ini(TipoInicializacao.Tarefa, "\\GoogleUpdateTaskMachineCore", "Agendador de Tarefas", "\"" + gupd.Caminho + "\" /c", gupd, "Habilitada"));
        ItemInicializacao wl = Ini(TipoInicializacao.Winlogon, "Shell", "HKLM\\...\\Winlogon", "explorer.exe", exp, "Padrão");
        wl.Detalhe = "Winlogon é só diagnóstico: correção pelo AntiSynaptics.";
        r.Inicializacao.Add(wl);

        AdicionarConexao(r, pSyn, "192.168.0.23", 49233, "203.0.113.45", 80);
        AdicionarConexao(r, pMin, "192.168.0.23", 49301, "203.0.113.99", 3333);
        AdicionarConexao(r, pAny, "192.168.0.23", 49410, "198.51.100.77", 443);
        AdicionarConexao(r, r.Processos[11], "192.168.0.23", 49512, "198.51.100.20", 443);
        return r;
    }

    static void AdicionarConexao(ResultadoDiagnostico r, ProcessoInfo p, string l, int pl, string rem, int pr)
    {
        ConexaoTcp c = new ConexaoTcp();
        c.Pid = p.Pid; c.Processo = p.Nome; c.Local = l; c.PortaLocal = pl; c.Remoto = rem; c.PortaRemota = pr;
        c.Estado = "Estabelecida"; c.Estabelecida = true; c.Externa = true;
        r.Conexoes.Add(c);
    }

    static AcaoRegistrada AcaoExemplo(int n, string tipo, string desc, string alvo, string chave)
    {
        AcaoRegistrada a = new AcaoRegistrada();
        a.Id = "20261211-080512-" + n.ToString("000"); a.Tipo = tipo; a.Descricao = desc; a.Alvo = alvo; a.ChaveItem = chave;
        a.Estado = EstadoAcao.Aplicada; a.Criada = "2026-12-11 08:05:12"; a.Aplicada = a.Criada;
        return a;
    }

    // ================================================================ captura e marcações

    static void Pausa()
    {
        for (int i = 0; i < 15; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); }
    }

    static object Campo(string nome) { return form.GetType().GetField(nome, Todos).GetValue(form); }
    static void Definir(string nome, object v) { form.GetType().GetField(nome, Todos).SetValue(form, v); }
    static void Chamar(string nome) { form.GetType().GetMethod(nome, Todos, null, Type.EmptyTypes, null).Invoke(form, null); }
    static Control Ctrl(string nome) { return (Control)Campo(nome); }

    static Control Botao(string texto) { return Achar(form, texto); }

    static Control Achar(Control pai, string texto)
    {
        foreach (Control c in pai.Controls)
        {
            if (c is Button && c.Text == texto && c.Visible) return c;
            Control x = Achar(c, texto);
            if (x != null) return x;
        }
        return null;
    }

    /// <summary>Retângulo de um controle em coordenadas da imagem da janela.</summary>
    static Rectangle Ret(Control c)
    {
        Rectangle t = c.RectangleToScreen(c.ClientRectangle);
        t.Offset(-form.Location.X, -form.Location.Y);
        return t;
    }

    static Rectangle Coluna(DataGridView g, string nome)
    {
        Rectangle r = g.GetColumnDisplayRectangle(g.Columns[nome].Index, true);
        r.Height = g.ColumnHeadersHeight;
        Rectangle t = g.RectangleToScreen(r);
        t.Offset(-form.Location.X, -form.Location.Y);
        return t;
    }

    static Rectangle Linha(DataGridView g, string nome)
    {
        foreach (DataGridViewRow row in g.Rows)
            if (Convert.ToString(row.Cells["Nome"].Value) == nome)
            {
                Rectangle r = g.GetRowDisplayRectangle(row.Index, true);
                Rectangle t = g.RectangleToScreen(r);
                t.Offset(-form.Location.X, -form.Location.Y);
                return t;
            }
        return Rectangle.Empty;
    }

    static Rectangle Unir(Control a, Control b) { return Rectangle.Union(Ret(a), Ret(b)); }

    /// <summary>Troca a pasta temporária pelo caminho neutro em todos os textos visíveis.</summary>
    static void Neutralizar(Control pai)
    {
        foreach (Control c in pai.Controls)
        {
            if ((c is Label || c is TextBox) && c.Text.IndexOf(pastaTemp, StringComparison.OrdinalIgnoreCase) >= 0)
                c.Text = c.Text.Replace(pastaTemp, PastaNeutra);
            if (c is Label && c.Text.StartsWith("Histórico: ")) c.Text = "Histórico: C:\\ProgramData\\EasyTI\\AliviaPC\\desfazer.xml";
            Neutralizar(c);
        }
    }

    static void Capturar(string arquivo, object[] marcas)
    {
        Neutralizar(form);
        Pausa();
        using (Bitmap b = new Bitmap(form.Width, form.Height))
        {
            form.DrawToBitmap(b, new Rectangle(0, 0, form.Width, form.Height));
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                for (int i = 0; i < marcas.Length; i++)
                {
                    Rectangle r = marcas[i] is Rectangle ? (Rectangle)marcas[i] : (marcas[i] == null ? Rectangle.Empty : Ret((Control)marcas[i]));
                    if (r.IsEmpty) continue;
                    Marcar(g, r, i + 1);
                }
            }
            b.Save(Path.Combine(saida, arquivo), ImageFormat.Png);
        }
        Console.WriteLine("  " + arquivo);
    }

    static readonly Color Vermelho = Color.FromArgb(220, 38, 38);

    static void Marcar(Graphics g, Rectangle r, int n)
    {
        r.Inflate(2, 2);
        using (Pen p = new Pen(Vermelho, 2.5f)) g.DrawRectangle(p, r);
        int d = 24;
        int x = Math.Max(2, r.Left - d / 2), y = Math.Max(2, r.Top - d / 2);
        using (SolidBrush f = new SolidBrush(Vermelho)) g.FillEllipse(f, x, y, d, d);
        using (Pen p = new Pen(Color.White, 2f)) g.DrawEllipse(p, x, y, d, d);
        using (Font fo = new Font("Segoe UI", 10f, FontStyle.Bold))
        using (StringFormat sf = new StringFormat())
        {
            sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center;
            g.DrawString(n.ToString(), fo, Brushes.White, new RectangleF(x, y + 1, d, d), sf);
        }
    }

    static void Recortar(string origem, string destino, Rectangle r, int margem)
    {
        r.Inflate(margem, margem);
        using (Bitmap b = new Bitmap(Path.Combine(saida, origem)))
        {
            r.Intersect(new Rectangle(0, 0, b.Width, b.Height));
            using (Bitmap c = b.Clone(r, b.PixelFormat)) c.Save(Path.Combine(saida, destino), ImageFormat.Png);
        }
        Console.WriteLine("  " + destino);
    }
}
