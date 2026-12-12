// EasyT.I - AliviaPC - janela principal: Diagnóstico | Suspeitos | Inicialização | Rede | Ações | Relatório
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using EasyTI.AliviaPC.Acoes;
using EasyTI.AliviaPC.Desfazer;
using EasyTI.AliviaPC.Diagnostico;
using EasyTI.AliviaPC.Nucleo;
using EasyTI.AliviaPC.Pontuacao;
using EasyTI.AliviaPC.Relatorio;

namespace EasyTI.AliviaPC.UI
{
    public class FormPrincipal : Form
    {
        // Barra superior
        Button btDiagnosticar, btAplicar, btDesfazerTudo, btRelatorio;
        NumericUpDown nuAmostra;
        ComboBox cbCliente;
        ProgressBar barra;
        Label lbStatus;
        TabControl abas;
        TextBox txLog;

        // Abas
        TextBox txResumo;
        ListView lvAlertas;
        Grade gProcessos, gInicializacao, gRede, gAcoes;
        CheckBox ckProcTodos, ckIniWindows, ckRedeTodas;
        TextBox txRede, txRelatorio;
        Label lbRelatorio;
        Button btAbrirHtml;

        // Estado
        ResultadoDiagnostico resultado;
        Medicao depois;
        string ultimoHtml;
        readonly DateTime inicioSessao = DateTime.Now;
        BackgroundWorker trabalhador;
        readonly bool admin = Program.EhAdministrador();

        public FormPrincipal()
        {
            Text = Caminhos.TituloJanela + " " + Program.Versao + "  -  diagnóstico e alívio reversível";
            Font = SystemFonts.MessageBoxFont;
            try { Icon = Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location); } catch { }
            AutoScaleMode = AutoScaleMode.Font;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1150, 720);
            MinimumSize = new Size(800, 500);
            MontarTela();
            Log.Mensagem += AoLogar;
            FormClosing += AoFechar;
            Shown += delegate
            {
                AtualizarAcoes();
                AtualizarBotoes();
                if (!admin)
                    MessageBox.Show(this, "O AliviaPC não está rodando como administrador.\r\nO diagnóstico fica incompleto e as ações estão desativadas.",
                        Caminhos.TituloJanela, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                int ativas = RegistroDesfazer.AtivasReversiveis().Count;
                if (ativas > 0) Status(ativas + " ação(ões) do AliviaPC ainda ativa(s) nesta máquina (veja a aba Ações).");
            };
        }

        // ================================================================ montagem da tela

        void MontarTela()
        {
            FlowLayoutPanel topo = new FlowLayoutPanel();
            topo.Dock = DockStyle.Top; topo.AutoSize = true; topo.Padding = new Padding(4); topo.WrapContents = true;
            btDiagnosticar = Botao("Diagnosticar", topo, AoDiagnosticar);
            btAplicar = Botao("Aplicar selecionados", topo, AoAplicar);
            btDesfazerTudo = Botao("Desfazer tudo", topo, AoDesfazerTudo);
            btRelatorio = Botao("Gerar relatório", topo, AoGerarRelatorio);
            Label lbA = new Label(); lbA.Text = "Amostragem (s):"; lbA.AutoSize = true; lbA.Margin = new Padding(16, 9, 2, 0);
            topo.Controls.Add(lbA);
            nuAmostra = new NumericUpDown(); nuAmostra.Minimum = 3; nuAmostra.Maximum = 300; nuAmostra.Width = 55; nuAmostra.Margin = new Padding(0, 6, 0, 0);
            nuAmostra.Value = Math.Max(3, Math.Min(300, Configuracao.Atual.SegundosAmostragem));
            topo.Controls.Add(nuAmostra);
            Label lbC = new Label(); lbC.Text = "Cliente:"; lbC.AutoSize = true; lbC.Margin = new Padding(16, 9, 2, 0);
            topo.Controls.Add(lbC);
            cbCliente = new ComboBox(); cbCliente.Width = 180; cbCliente.Margin = new Padding(0, 6, 4, 0);
            cbCliente.DropDownStyle = ComboBoxStyle.DropDown;
            CarregarClientes(null);
            topo.Controls.Add(cbCliente);
            Botao("Lista do cliente...", topo, AoEditarCliente);

            Panel progresso = new Panel(); progresso.Dock = DockStyle.Top; progresso.Height = 26; progresso.Padding = new Padding(6, 2, 6, 4);
            barra = new ProgressBar(); barra.Dock = DockStyle.Left; barra.Width = 260;
            lbStatus = new Label(); lbStatus.Dock = DockStyle.Fill; lbStatus.TextAlign = ContentAlignment.MiddleLeft; lbStatus.Padding = new Padding(8, 0, 0, 0);
            lbStatus.Text = "Modo diagnóstico: nada é alterado até você clicar em \"Aplicar selecionados\".";
            progresso.Controls.Add(lbStatus); progresso.Controls.Add(barra);

            txLog = new TextBox(); txLog.Dock = DockStyle.Bottom; txLog.Height = 80; txLog.Multiline = true; txLog.ReadOnly = true;
            txLog.ScrollBars = ScrollBars.Vertical; txLog.Font = new Font(FontFamily.GenericMonospace, 8.25f); txLog.BackColor = SystemColors.Window;

            abas = new TabControl(); abas.Dock = DockStyle.Fill;
            abas.TabPages.Add(AbaDiagnostico());
            abas.TabPages.Add(AbaSuspeitos());
            abas.TabPages.Add(AbaInicializacao());
            abas.TabPages.Add(AbaRede());
            abas.TabPages.Add(AbaAcoes());
            abas.TabPages.Add(AbaRelatorio());

            Controls.Add(abas);
            Controls.Add(txLog);
            Controls.Add(progresso);
            Controls.Add(topo);
        }

        static Button Botao(string texto, Control pai, EventHandler clique)
        {
            Button b = new Button(); b.Text = texto; b.AutoSize = true; b.Padding = new Padding(6, 2, 6, 2);
            b.Click += clique;
            pai.Controls.Add(b);
            return b;
        }

        static FlowLayoutPanel BarraAba(TabPage aba)
        {
            FlowLayoutPanel f = new FlowLayoutPanel(); f.Dock = DockStyle.Bottom; f.AutoSize = true; f.Padding = new Padding(2);
            aba.Controls.Add(f);
            return f;
        }

        TabPage AbaDiagnostico()
        {
            TabPage t = new TabPage("Diagnóstico");
            SplitContainer sp = new SplitContainer(); sp.Dock = DockStyle.Fill; sp.Orientation = Orientation.Horizontal; sp.SplitterDistance = 260;
            txResumo = new TextBox(); txResumo.Dock = DockStyle.Fill; txResumo.Multiline = true; txResumo.ReadOnly = true;
            txResumo.ScrollBars = ScrollBars.Both; txResumo.WordWrap = false; txResumo.BackColor = SystemColors.Window;
            txResumo.Font = new Font(FontFamily.GenericMonospace, 9f);
            txResumo.Text = "Clique em \"Diagnosticar\". O diagnóstico só lê a máquina: nada é alterado.\r\n\r\n" +
                            "Depois, confira as abas Suspeitos e Inicialização. Itens de pontuação Alta vêm pré-marcados;\r\n" +
                            "itens PRESERVADOS (preservar.txt) e componentes do Windows não podem ser marcados.";
            sp.Panel1.Controls.Add(txResumo);
            lvAlertas = new ListView(); lvAlertas.Dock = DockStyle.Fill; lvAlertas.View = View.Details; lvAlertas.FullRowSelect = true;
            lvAlertas.Columns.Add("Gravidade", 90); lvAlertas.Columns.Add("Alerta", 900);
            lvAlertas.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            sp.Panel2.Controls.Add(lvAlertas);
            t.Controls.Add(sp);
            FlowLayoutPanel b = BarraAba(t);
            Botao("Abrir preservar.txt", b, delegate { AbrirNoBloco(Caminhos.ArquivoPreservar); });
            Botao("Abrir iocs.txt", b, delegate { AbrirNoBloco(Caminhos.ArquivoIocs); });
            Botao("Abrir config.xml", b, delegate { AbrirNoBloco(Caminhos.ArquivoConfig); });
            Botao("Abrir pasta de logs", b, delegate { AbrirPasta(Caminhos.PastaLogs); });
            return t;
        }

        TabPage AbaSuspeitos()
        {
            TabPage t = new TabPage("Suspeitos");
            gProcessos = new Grade(true);
            gProcessos.Numero("Pontos", "Pontos", 55, "0");
            gProcessos.Texto("Nivel", "Nível", 80);
            gProcessos.Numero("Pid", "PID", 55, "0");
            gProcessos.Texto("Nome", "Nome", 150);
            gProcessos.Numero("Cpu", "CPU %", 55, "0.0");
            gProcessos.Numero("Ram", "RAM MB", 65, "0.0");
            gProcessos.Numero("Io", "I/O MB", 60, "0.0");
            gProcessos.Texto("Assinatura", "Assinatura", 150);
            gProcessos.Texto("Empresa", "Empresa", 130);
            gProcessos.Texto("Caminho", "Caminho", 260);
            gProcessos.Texto("Pai", "Pai", 110);
            gProcessos.Texto("Conexoes", "Conexões externas", 130);
            gProcessos.Texto("Acao", "Ação", 80);
            gProcessos.Preencher(gProcessos.Texto("Motivos", "Motivos / observações", 300));
            t.Controls.Add(gProcessos);
            FlowLayoutPanel b = BarraAba(t);
            ckProcTodos = new CheckBox(); ckProcTodos.Text = "Mostrar todos os processos"; ckProcTodos.AutoSize = true; ckProcTodos.Checked = true;
            ckProcTodos.Margin = new Padding(3, 7, 12, 0);
            ckProcTodos.CheckedChanged += delegate { PreencherProcessos(); };
            b.Controls.Add(ckProcTodos);
            Botao("Copiar linha", b, delegate { CopiarLinha(gProcessos); });
            Botao("Abrir local do arquivo", b, delegate { AbrirLocal(gProcessos, "Caminho"); });
            Botao("Encerrar processo selecionado...", b, AoEncerrar);
            return t;
        }

        TabPage AbaInicializacao()
        {
            TabPage t = new TabPage("Inicialização");
            gInicializacao = new Grade(true);
            gInicializacao.Numero("Pontos", "Pontos", 55, "0");
            gInicializacao.Texto("Nivel", "Nível", 80);
            gInicializacao.Texto("Tipo", "Tipo", 110);
            gInicializacao.Texto("Nome", "Nome", 170);
            gInicializacao.Texto("Estado", "Estado", 120);
            gInicializacao.Texto("Assinatura", "Assinatura", 150);
            gInicializacao.Texto("Comando", "Comando", 280);
            gInicializacao.Texto("Local", "Local", 200);
            gInicializacao.Texto("Acao", "Ação", 80);
            gInicializacao.Preencher(gInicializacao.Texto("Motivos", "Motivos / observações", 300));
            t.Controls.Add(gInicializacao);
            FlowLayoutPanel b = BarraAba(t);
            ckIniWindows = new CheckBox(); ckIniWindows.Text = "Mostrar itens do Windows"; ckIniWindows.AutoSize = true;
            ckIniWindows.Margin = new Padding(3, 7, 12, 0);
            ckIniWindows.CheckedChanged += delegate { PreencherInicializacao(); };
            b.Controls.Add(ckIniWindows);
            Botao("Copiar linha", b, delegate { CopiarLinha(gInicializacao); });
            return t;
        }

        TabPage AbaRede()
        {
            TabPage t = new TabPage("Rede");
            SplitContainer sp = new SplitContainer(); sp.Dock = DockStyle.Fill; sp.Orientation = Orientation.Horizontal; sp.SplitterDistance = 330;
            gRede = new Grade(false);
            gRede.Texto("Processo", "Processo", 170);
            gRede.Numero("Pid", "PID", 55, "0");
            gRede.Texto("Remoto", "Remoto", 220);
            gRede.Texto("Local", "Local", 200);
            gRede.Texto("Estado", "Estado", 100);
            gRede.Texto("Externa", "Externa", 60);
            gRede.Preencher(gRede.Texto("Indicador", "Indicador (iocs.txt)", 200));
            sp.Panel1.Controls.Add(gRede);
            txRede = new TextBox(); txRede.Dock = DockStyle.Fill; txRede.Multiline = true; txRede.ReadOnly = true; txRede.ScrollBars = ScrollBars.Both;
            txRede.WordWrap = false; txRede.BackColor = SystemColors.Window;
            sp.Panel2.Controls.Add(txRede);
            t.Controls.Add(sp);
            FlowLayoutPanel b = BarraAba(t);
            ckRedeTodas = new CheckBox(); ckRedeTodas.Text = "Mostrar também conexões locais e portas escutando"; ckRedeTodas.AutoSize = true;
            ckRedeTodas.Margin = new Padding(3, 7, 12, 0);
            ckRedeTodas.CheckedChanged += delegate { PreencherRede(); };
            b.Controls.Add(ckRedeTodas);
            return t;
        }

        TabPage AbaAcoes()
        {
            TabPage t = new TabPage("Ações");
            gAcoes = new Grade(true);
            gAcoes.Texto("Id", "Id", 140);
            gAcoes.Texto("Data", "Data", 120);
            gAcoes.Texto("Tipo", "Tipo", 120);
            gAcoes.Texto("Estado", "Estado", 130);
            gAcoes.Texto("Descricao", "Ação", 380);
            gAcoes.Preencher(gAcoes.Texto("Detalhe", "Alvo / erro", 300));
            t.Controls.Add(gAcoes);
            FlowLayoutPanel b = BarraAba(t);
            Botao("Desfazer selecionados", b, AoDesfazerSelecionados);
            Botao("Atualizar lista", b, delegate { RegistroDesfazer.Recarregar(); AtualizarAcoes(); });
            Label l = new Label(); l.AutoSize = true; l.Margin = new Padding(12, 8, 0, 0);
            l.Text = "Histórico: " + Caminhos.ArquivoDesfazer;
            b.Controls.Add(l);
            return t;
        }

        TabPage AbaRelatorio()
        {
            TabPage t = new TabPage("Relatório");
            txRelatorio = new TextBox(); txRelatorio.Dock = DockStyle.Fill; txRelatorio.Multiline = true; txRelatorio.ReadOnly = true;
            txRelatorio.ScrollBars = ScrollBars.Both; txRelatorio.WordWrap = false; txRelatorio.BackColor = SystemColors.Window;
            txRelatorio.Font = new Font(FontFamily.GenericMonospace, 9f);
            t.Controls.Add(txRelatorio);
            FlowLayoutPanel b = BarraAba(t);
            Botao("Gerar relatório", b, AoGerarRelatorio);
            btAbrirHtml = Botao("Abrir relatório HTML", b, delegate { if (ultimoHtml != null) Abrir(ultimoHtml); });
            Botao("Abrir pasta de relatórios", b, delegate { AbrirPasta(Caminhos.PastaRelatorios); });
            lbRelatorio = new Label(); lbRelatorio.AutoSize = true; lbRelatorio.Margin = new Padding(12, 8, 0, 0);
            b.Controls.Add(lbRelatorio);
            return t;
        }

        // ================================================================ diagnóstico

        void CarregarClientes(string selecionar)
        {
            cbCliente.Items.Clear();
            cbCliente.Items.Add(SemCliente);
            foreach (string c in Clientes.Listar()) cbCliente.Items.Add(c);
            cbCliente.Text = selecionar ?? SemCliente;
        }

        const string SemCliente = "(nenhum)";

        /// <summary>Nome do cliente digitado/escolhido, ou null.</summary>
        string ClienteEscolhido()
        {
            string t = cbCliente.Text;
            return t == SemCliente ? null : Clientes.NomeValido(t);
        }

        void AoEditarCliente(object s, EventArgs e)
        {
            string c = ClienteEscolhido();
            if (c == null)
            {
                MessageBox.Show(this, "Digite o nome do cliente na caixa \"Cliente\" (ex.: Auto Center Silva).\r\n" +
                    "A lista é criada em " + Clientes.Pasta + " e somada ao preservar.txt no diagnóstico.",
                    Caminhos.TituloJanela, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                string arq = Clientes.Criar(c);
                CarregarClientes(c);
                AbrirNoBloco(arq);
                Status("Edite e salve a lista do cliente; depois clique em Diagnosticar.");
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Caminhos.TituloJanela, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        void AoDiagnosticar(object s, EventArgs e)
        {
            Configuracao.Atual.SegundosAmostragem = (int)nuAmostra.Value;
            string cliente = ClienteEscolhido();
            if (cliente != null && !File.Exists(Clientes.Arquivo(cliente)))
            {
                DialogResult dr = MessageBox.Show(this, "O cliente \"" + cliente + "\" ainda não tem lista.\r\n\r\n" +
                    "Sim = criar a lista agora (vazia, a partir do modelo)\r\nNão = diagnosticar sem lista de cliente\r\nCancelar = voltar",
                    Caminhos.TituloJanela, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (dr == DialogResult.Cancel) return;
                if (dr == DialogResult.Yes) { Clientes.Criar(cliente); CarregarClientes(cliente); }
                else cliente = null;
            }
            Ocupado(true);
            txLog.Clear();
            trabalhador = new BackgroundWorker();
            trabalhador.WorkerReportsProgress = true;
            trabalhador.DoWork += delegate(object o, DoWorkEventArgs a)
            {
                BackgroundWorker bw = (BackgroundWorker)o;
                ListaPadroes iocs = ListaPadroes.Carregar(Caminhos.ArquivoIocs);
                ListaPadroes preservar = Clientes.CarregarPreservar(cliente);
                ResultadoDiagnostico r = Diagnosticador.Executar(iocs, delegate(int pct, string etapa) { bw.ReportProgress(pct, etapa); });
                r.Cliente = cliente ?? "";
                bw.ReportProgress(100, "Pontuando...");
                new Pontuador(Configuracao.Atual, iocs, preservar).Avaliar(r);
                Diagnosticador.GerarAlertas(r);
                a.Result = r;
            };
            trabalhador.ProgressChanged += delegate(object o, ProgressChangedEventArgs a)
            {
                barra.Value = Math.Max(0, Math.Min(100, a.ProgressPercentage));
                Status(Convert.ToString(a.UserState));
            };
            trabalhador.RunWorkerCompleted += delegate(object o, RunWorkerCompletedEventArgs a)
            {
                Ocupado(false);
                if (a.Error != null)
                {
                    Log.Erro("Falha no diagnóstico: " + a.Error);
                    MessageBox.Show(this, "Falha no diagnóstico:\r\n" + a.Error.Message, Caminhos.TituloJanela, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                resultado = (ResultadoDiagnostico)a.Result;
                depois = null;
                MostrarResultado();
                int marcados = ContarMarcados();
                Status("Diagnóstico concluído em " + Util.Duracao(resultado.Fim - resultado.Inicio) + ". " +
                       resultado.Alertas.Count + " alerta(s); " + marcados + " item(ns) de pontuação Alta pré-marcado(s).");
            };
            trabalhador.RunWorkerAsync();
        }

        void MostrarResultado()
        {
            ResultadoDiagnostico r = resultado;
            InfoSistema s = r.Sistema;
            StringBuilder sb = new StringBuilder();
            if (r.Cliente.Length > 0) sb.AppendLine("Cliente: " + r.Cliente + "  (preservar.txt + clientes\\" + r.Cliente + ".txt)");
            sb.AppendLine(s.Computador + "  |  " + (s.Windows + " " + s.ServicePack).Trim() + "  |  " + s.Arquitetura + "  |  usuário " + s.Usuario);
            sb.AppendLine("CPU: " + s.Cpu + " (" + s.Nucleos + " núcleos)    RAM: " + Util.Bytes(s.RamLivre) + " livre de " + Util.Bytes(s.RamTotal));
            sb.AppendLine("Ligada há " + Util.Duracao(s.Uptime) + "    Reinício pendente: " + (s.ReinicioPendente.Count == 0 ? "não" : string.Join("; ", s.ReinicioPendente.ToArray())));
            sb.AppendLine("Durante a amostragem: " + r.Antes.Texto);
            foreach (InfoUnidade u in s.Unidades)
                sb.AppendLine("Unidade " + u.Letra + "  " + Util.Bytes(u.Livre) + " livre de " + Util.Bytes(u.Total) + " (" + u.PercentualLivre.ToString("0") + "%)");
            foreach (InfoDisco d in r.Discos) sb.AppendLine("Disco " + d.Modelo + "  |  " + d.Tipo + (d.Interface.Length > 0 ? " " + d.Interface : "") + "  |  " + d.TextoSaude);
            sb.AppendLine("Temp: usuário " + Util.Bytes(s.TamanhoTempUsuario) + ", Windows " + Util.Bytes(s.TamanhoTempWindows) + (s.TempParcial ? " (contagem parcial)" : ""));
            if (r.Antivirus.Count == 0) sb.AppendLine("Antivírus: nenhum registrado na Central de Segurança");
            foreach (InfoAntivirus av in r.Antivirus) sb.AppendLine("Antivírus: " + av.Nome + " (" + av.Estado + ")");
            int pa = 0, pm = 0, ia = 0, im = 0;
            foreach (ProcessoInfo p in r.Processos) if (p.PodeAgir) { if (p.Nivel == Nivel.Alto) pa++; else if (p.Nivel == Nivel.Medio) pm++; }
            foreach (ItemInicializacao i in r.Inicializacao) if (i.PodeAgir) { if (i.Nivel == Nivel.Alto) ia++; else if (i.Nivel == Nivel.Medio) im++; }
            sb.AppendLine();
            sb.AppendLine("Processos: " + r.Processos.Count + " (" + pa + " Alto, " + pm + " Médio)    Inicialização: " + r.Inicializacao.Count + " itens (" + ia + " Alto, " + im + " Médio)    Conexões TCP: " + r.Conexoes.Count);
            if (r.IocsEmDisco.Count > 0 || r.Sequestros.Count > 0)
                sb.AppendLine("ATENÇÃO: há indicadores de vírus. O AliviaPC não remove vírus: rode o AntiSynaptics depois.");
            txResumo.Text = sb.ToString();

            lvAlertas.Items.Clear();
            foreach (Alerta a in r.Alertas)
            {
                ListViewItem li = new ListViewItem(a.Gravidade == Gravidade.Critico ? "CRÍTICO" : a.Gravidade == Gravidade.Aviso ? "Aviso" : "Info");
                li.SubItems.Add(a.Texto);
                li.BackColor = a.Gravidade == Gravidade.Critico ? Grade.CorAlto : a.Gravidade == Gravidade.Aviso ? Grade.CorMedio : SystemColors.Window;
                lvAlertas.Items.Add(li);
            }
            if (r.Alertas.Count == 0) lvAlertas.Items.Add(new ListViewItem(new string[] { "", "Nenhum alerta." }));

            PreencherProcessos();
            PreencherInicializacao();
            PreencherRede();
            AtualizarAcoes();
            AtualizarBotoes();
        }

        bool PreMarcar(ItemAvaliado it)
        {
            return it.Nivel == Nivel.Alto && Executor.MotivoBloqueio(it) == null;
        }

        void PreencherProcessos()
        {
            if (resultado == null) return;
            gProcessos.Rows.Clear();
            foreach (ProcessoInfo p in resultado.Processos)
            {
                if (!ckProcTodos.Checked && p.Nivel == Nivel.Baixo && !p.IocBateu) continue;
                string bloqueio = Executor.MotivoBloqueio(p);
                string obs = p.TextoMotivos;
                if (p.Preservado) obs = p.MotivoPreservado + (obs.Length > 0 ? " | " + obs : "");
                else if (p.Protegido) obs = "protegido: " + p.MotivoProtegido + (obs.Length > 0 ? " | " + obs : "");
                if (p.LinhaComando.Length > 0) obs += (obs.Length > 0 ? " | " : "") + "cmd: " + p.LinhaComando;
                string ass = p.Arquivo != null ? p.Arquivo.TextoAssinatura : "";
                if (p.Carga != null) ass += " | carga: " + p.Carga.TextoAssinatura;
                int i = gProcessos.Rows.Add(PreMarcar(p), (double)p.Pontos, p.TextoNivel, (double)p.Pid, p.Nome, p.CpuMedia, p.RamBytes / 1048576.0,
                    p.IoBytesPeriodo / 1048576.0, ass, p.Arquivo != null ? p.Arquivo.Empresa : "", p.Caminho,
                    p.PaiNome.Length > 0 ? p.PaiNome + " (" + p.PaiPid + ")" : "", string.Join(", ", p.ConexoesExternas.ToArray()),
                    TextoAcao("PROC|" + p.Pid + "|" + p.Inicio.Ticks), obs);
                DataGridViewRow row = gProcessos.Rows[i];
                row.Tag = p;
                Grade.Estilizar(row, p, bloqueio != null);
                if (bloqueio != null) row.Cells["Sel"].ToolTipText = bloqueio;
            }
        }

        void PreencherInicializacao()
        {
            if (resultado == null) return;
            gInicializacao.Rows.Clear();
            foreach (ItemInicializacao it in resultado.Inicializacao)
            {
                if (!ckIniWindows.Checked && it.Protegido && !it.IocBateu && it.Tipo != TipoInicializacao.Winlogon) continue;
                string bloqueio = Executor.MotivoBloqueio(it);
                string obs = it.TextoMotivos;
                if (it.Preservado) obs = it.MotivoPreservado + (obs.Length > 0 ? " | " + obs : "");
                else if (it.Protegido) obs = "protegido: " + it.MotivoProtegido + (obs.Length > 0 ? " | " + obs : "");
                if (it.Detalhe.Length > 0) obs += (obs.Length > 0 ? " | " : "") + it.Detalhe;
                string ass = it.Arquivo != null ? it.Arquivo.TextoAssinatura : "";
                if (it.Carga != null) ass += " | carga: " + it.Carga.TextoAssinatura;
                int i = gInicializacao.Rows.Add(PreMarcar(it), (double)it.Pontos, it.TextoNivel, it.TextoTipo, it.Nome, it.Estado, ass,
                    it.Comando, it.Local, TextoAcao(it.Chave), obs);
                DataGridViewRow row = gInicializacao.Rows[i];
                row.Tag = it;
                Grade.Estilizar(row, it, bloqueio != null);
                if (bloqueio != null) row.Cells["Sel"].ToolTipText = bloqueio;
            }
        }

        void PreencherRede()
        {
            if (resultado == null) return;
            gRede.Rows.Clear();
            List<ConexaoTcp> l = new List<ConexaoTcp>(resultado.Conexoes);
            l.Sort(delegate(ConexaoTcp a, ConexaoTcp b)
            {
                int pa = (a.IocIp.Length > 0 ? 4 : 0) + (a.Externa ? 2 : 0) + (a.Estabelecida ? 1 : 0);
                int pb = (b.IocIp.Length > 0 ? 4 : 0) + (b.Externa ? 2 : 0) + (b.Estabelecida ? 1 : 0);
                return pb.CompareTo(pa);
            });
            foreach (ConexaoTcp c in l)
            {
                if (!ckRedeTodas.Checked && !(c.Externa && c.Estabelecida) && c.IocIp.Length == 0) continue;
                int i = gRede.Rows.Add(c.Processo, (double)c.Pid, c.Remoto + ":" + c.PortaRemota, c.Local + ":" + c.PortaLocal, c.Estado, c.Externa ? "sim" : "", c.IocIp);
                if (c.IocIp.Length > 0) gRede.Rows[i].DefaultCellStyle.BackColor = Grade.CorAlto;
            }
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("PROXY");
            if (resultado.Proxy.Count == 0) sb.AppendLine("  nenhum");
            foreach (string p in resultado.Proxy) sb.AppendLine("  " + p);
            sb.AppendLine();
            sb.AppendLine("SERVIDORES DNS");
            foreach (string d in resultado.Dns) sb.AppendLine("  " + d);
            foreach (string d in resultado.DnsSuspeitos) sb.AppendLine("  ATENÇÃO: DNS público não conhecido " + d);
            sb.AppendLine();
            sb.AppendLine("ARQUIVO HOSTS (" + resultado.ArquivoHosts + ") - entradas além de localhost");
            if (resultado.HostsNaoPadrao.Count == 0) sb.AppendLine("  nenhuma");
            foreach (string h in resultado.HostsNaoPadrao) sb.AppendLine("  " + h);
            txRede.Text = sb.ToString();
        }

        static string TextoAcao(string chave)
        {
            AcaoRegistrada a = RegistroDesfazer.AtivaParaItem(chave);
            if (a == null) return "";
            return a.Tipo == AcaoProcesso.TipoSuspender ? "Suspenso" : a.Tipo == AcaoProcesso.TipoEncerrar ? "Encerrado" : "Desativado";
        }

        int ContarMarcados()
        {
            int n = 0;
            foreach (DataGridViewRow r in gProcessos.Rows) if (Grade.Marcado(r)) n++;
            foreach (DataGridViewRow r in gInicializacao.Rows) if (Grade.Marcado(r)) n++;
            return n;
        }

        // ================================================================ ações

        void AoAplicar(object s, EventArgs e)
        {
            if (resultado == null) return;
            List<ItemAvaliado> itens = new List<ItemAvaliado>();
            int np = 0, ni = 0;
            foreach (DataGridViewRow r in gProcessos.Rows) if (Grade.Marcado(r)) { itens.Add((ItemAvaliado)r.Tag); np++; }
            foreach (DataGridViewRow r in gInicializacao.Rows) if (Grade.Marcado(r)) { itens.Add((ItemAvaliado)r.Tag); ni++; }
            if (itens.Count == 0)
            {
                MessageBox.Show(this, "Nenhum item marcado nas abas Suspeitos e Inicialização.", Caminhos.TituloJanela, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Serão aplicadas " + itens.Count + " ação(ões):");
            if (np > 0) sb.AppendLine("  - " + np + " processo(s) SUSPENSO(S) (não encerrados)");
            if (ni > 0) sb.AppendLine("  - " + ni + " item(ns) de inicialização desativado(s) (com backup)");
            sb.AppendLine();
            int k = 0;
            foreach (ItemAvaliado it in itens) { if (k++ >= 12) { sb.AppendLine("  ..."); break; } sb.AppendLine("  " + Executor.Nome(it)); }
            sb.AppendLine();
            sb.AppendLine("Tudo é registrado no desfazer.xml e pode ser desfeito. Continuar?");
            if (MessageBox.Show(this, sb.ToString(), Caminhos.TituloJanela, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            Medicao antes = resultado.Antes;
            Executar("Aplicando ações...", delegate
            {
                ResultadoLote lote = Executor.Aplicar(itens, antes);
                if (lote.Ok > 0)
                {
                    Log.Info("Medindo CPU e RAM depois das ações (5 s)...");
                    System.Threading.Thread.Sleep(2000);
                    depois = Sistema.Medir(3000);
                    Log.Info("Antes:  " + (RegistroDesfazer.Dados.MedicaoAntes ?? antes).Texto);
                    Log.Info("Depois: " + depois.Texto);
                }
                return lote;
            });
        }

        void AoDesfazerTudo(object s, EventArgs e)
        {
            int n = RegistroDesfazer.AtivasReversiveis().Count;
            if (n == 0)
            {
                MessageBox.Show(this, "Não há ações ativas para desfazer.", Caminhos.TituloJanela, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, "Desfazer as " + n + " ação(ões) ativa(s) do AliviaPC nesta máquina?\r\n(Processos encerrados não são reabertos em lote.)",
                    Caminhos.TituloJanela, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Executar("Desfazendo...", delegate { return Executor.DesfazerTodas(null); });
        }

        void AoDesfazerSelecionados(object s, EventArgs e)
        {
            List<AcaoRegistrada> sel = new List<AcaoRegistrada>();
            foreach (DataGridViewRow r in gAcoes.Rows) if (Grade.Marcado(r)) sel.Add((AcaoRegistrada)r.Tag);
            if (sel.Count == 0) return;
            bool temEncerrar = false;
            foreach (AcaoRegistrada a in sel) if (a.Tipo == AcaoProcesso.TipoEncerrar) temEncerrar = true;
            string msg = "Desfazer " + sel.Count + " ação(ões) selecionada(s)?";
            if (temEncerrar) msg += "\r\n\r\nATENÇÃO: desfazer um encerramento REABRE o programa (como administrador).";
            if (MessageBox.Show(this, msg, Caminhos.TituloJanela, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Executar("Desfazendo...", delegate
            {
                ResultadoLote r = new ResultadoLote();
                foreach (AcaoRegistrada a in sel)
                {
                    try { Executor.DesfazerUma(a, true); r.Ok++; }
                    catch (Exception ex) { r.Falhas++; r.Mensagens.Add(a.Descricao + ": " + ex.Message); }
                }
                return r;
            });
        }

        void AoEncerrar(object s, EventArgs e)
        {
            if (gProcessos.CurrentRow == null || gProcessos.CurrentRow.Tag == null) return;
            ProcessoInfo p = (ProcessoInfo)gProcessos.CurrentRow.Tag;
            string bloqueio = Executor.MotivoBloqueio(p);
            if (bloqueio != null && bloqueio != "já está suspenso")
            {
                MessageBox.Show(this, "Não é possível encerrar " + p.Nome + ":\r\n" + bloqueio, Caminhos.TituloJanela, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            // Dupla confirmação: encerrar não é reversível como suspender
            if (MessageBox.Show(this, "Encerrar " + p.Nome + " (PID " + p.Pid + ")?\r\n\r\n" + p.Caminho +
                    "\r\n\r\nPrefira SUSPENDER (Aplicar selecionados): é reversível. Encerrar fecha o programa e dados não salvos são perdidos.",
                    Caminhos.TituloJanela + " - confirmação 1 de 2", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (MessageBox.Show(this, "Tem certeza? O processo " + p.Nome + " será ENCERRADO agora.",
                    Caminhos.TituloJanela + " - confirmação 2 de 2", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Executar("Encerrando...", delegate
            {
                ResultadoLote r = new ResultadoLote();
                AcaoRegistrada a = Executor.Encerrar(p);
                if (a.Estado == EstadoAcao.Aplicada) r.Ok++; else { r.Falhas++; r.Mensagens.Add(a.Erro); }
                return r;
            });
        }

        delegate ResultadoLote Tarefa();

        /// <summary>Roda uma operação em segundo plano e atualiza a tela no fim.</summary>
        void Executar(string texto, Tarefa tarefa)
        {
            Ocupado(true);
            barra.Style = ProgressBarStyle.Marquee;
            Status(texto);
            BackgroundWorker bw = new BackgroundWorker();
            bw.DoWork += delegate(object o, DoWorkEventArgs a) { a.Result = tarefa(); };
            bw.RunWorkerCompleted += delegate(object o, RunWorkerCompletedEventArgs a)
            {
                barra.Style = ProgressBarStyle.Blocks;
                barra.Value = 0;
                Ocupado(false);
                if (a.Error != null)
                {
                    MessageBox.Show(this, a.Error.Message, Caminhos.TituloJanela, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                ResultadoLote r = (ResultadoLote)a.Result;
                Status("Concluído: " + r.Resumo + "." + (depois != null ? "  Depois: " + depois.Texto : ""));
                if (r.Falhas > 0 || r.Ignorados > 0)
                {
                    List<string> prob = new List<string>();
                    foreach (string m in r.Mensagens) if (!m.StartsWith("OK:") && !m.StartsWith("DESFEITO:")) prob.Add(m);
                    MessageBox.Show(this, r.Resumo + "\r\n\r\n" + string.Join("\r\n", prob.ToArray()), Caminhos.TituloJanela, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                PreencherProcessos();
                PreencherInicializacao();
                AtualizarAcoes();
                AtualizarBotoes();
            };
            bw.RunWorkerAsync();
        }

        void AtualizarAcoes()
        {
            gAcoes.Rows.Clear();
            List<AcaoRegistrada> l;
            try { l = new List<AcaoRegistrada>(RegistroDesfazer.Dados.Acoes); }
            catch (Exception ex) { Status("Erro no desfazer.xml: " + ex.Message); return; }
            l.Reverse();
            foreach (AcaoRegistrada a in l)
            {
                bool ativa = a.Estado == EstadoAcao.Aplicada || a.Estado == EstadoAcao.FalhaAoDesfazer || a.Estado == EstadoAcao.Pendente;
                int i = gAcoes.Rows.Add(false, a.Id, a.Criada, a.Tipo, a.TextoEstado, a.Descricao, a.Alvo + (a.Erro.Length > 0 ? " | " + a.Erro : ""));
                DataGridViewRow row = gAcoes.Rows[i];
                row.Tag = a;
                if (!ativa) { row.Cells["Sel"].ReadOnly = true; row.DefaultCellStyle.ForeColor = SystemColors.GrayText; }
                else if (a.Estado != EstadoAcao.Aplicada) row.DefaultCellStyle.BackColor = Grade.CorAlto;
                else row.DefaultCellStyle.BackColor = Grade.CorMedio;
            }
        }

        // ================================================================ relatório

        void AoGerarRelatorio(object s, EventArgs e)
        {
            if (resultado == null)
            {
                MessageBox.Show(this, "Faça o diagnóstico primeiro.", Caminhos.TituloJanela, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                string txt;
                ultimoHtml = GeradorRelatorio.Gerar(resultado, depois, inicioSessao, out txt);
                txRelatorio.Text = File.ReadAllText(txt);
                lbRelatorio.Text = ultimoHtml;
                abas.SelectedIndex = abas.TabPages.Count - 1;
                Status("Relatório gerado: " + ultimoHtml);
                AtualizarBotoes();
            }
            catch (Exception ex)
            {
                Log.Erro("Falha ao gerar relatório: " + ex);
                MessageBox.Show(this, "Falha ao gerar o relatório:\r\n" + ex.Message, Caminhos.TituloJanela, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ================================================================ utilidades

        void Ocupado(bool sim)
        {
            UseWaitCursor = sim;
            btDiagnosticar.Enabled = !sim;
            nuAmostra.Enabled = !sim;
            cbCliente.Enabled = !sim;
            if (sim) { btAplicar.Enabled = false; btDesfazerTudo.Enabled = false; btRelatorio.Enabled = false; }
            else AtualizarBotoes();
        }

        void AtualizarBotoes()
        {
            btAplicar.Enabled = admin && resultado != null;
            btRelatorio.Enabled = resultado != null;
            btAbrirHtml.Enabled = ultimoHtml != null;
            int ativas = 0;
            try { ativas = RegistroDesfazer.AtivasReversiveis().Count; } catch { }
            btDesfazerTudo.Enabled = admin && ativas > 0;
            btDesfazerTudo.Text = ativas > 0 ? "Desfazer tudo (" + ativas + ")" : "Desfazer tudo";
        }

        void Status(string t) { lbStatus.Text = t; }

        void AoLogar(string nivel, string texto)
        {
            if (nivel == "INFO" && texto.StartsWith("Arquivo não encontrado")) nivel = "AVISO";
            string linha = DateTime.Now.ToString("HH:mm:ss") + " " + (nivel == "INFO" ? "" : "[" + nivel + "] ") + texto + "\r\n";
            if (IsDisposed) return;
            try
            {
                if (InvokeRequired) BeginInvoke((MethodInvoker)delegate { AnexarLog(linha); });
                else AnexarLog(linha);
            }
            catch (InvalidOperationException) { }
        }

        void AnexarLog(string linha)
        {
            if (txLog.TextLength > 60000) txLog.Text = txLog.Text.Substring(30000);
            txLog.AppendText(linha);
        }

        void AoFechar(object s, FormClosingEventArgs e)
        {
            if (trabalhador != null && trabalhador.IsBusy) { e.Cancel = true; return; }
            int suspensos = 0;
            foreach (AcaoRegistrada a in RegistroDesfazer.AtivasReversiveis()) if (a.Tipo == AcaoProcesso.TipoSuspender) suspensos++;
            if (suspensos > 0)
            {
                DialogResult r = MessageBox.Show(this, suspensos + " processo(s) continuam SUSPENSOS pelo AliviaPC.\r\n\r\n" +
                    "Sim = retomar os processos suspensos antes de sair\r\nNão = sair e deixar suspensos (dá para retomar depois com /desfazer)\r\nCancelar = voltar",
                    Caminhos.TituloJanela, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) { e.Cancel = true; return; }
                if (r == DialogResult.Yes)
                    foreach (AcaoRegistrada a in RegistroDesfazer.AtivasReversiveis())
                        if (a.Tipo == AcaoProcesso.TipoSuspender) { try { Executor.DesfazerUma(a, true); } catch { } }
            }
            Log.Mensagem -= AoLogar;
        }

        void CopiarLinha(Grade g)
        {
            if (g.CurrentRow == null) return;
            StringBuilder sb = new StringBuilder();
            foreach (DataGridViewCell c in g.CurrentRow.Cells)
                if (g.Columns[c.ColumnIndex].Name != "Sel") sb.Append(g.Columns[c.ColumnIndex].HeaderText + ": " + c.FormattedValue + "\r\n");
            try { Clipboard.SetText(sb.ToString()); Status("Linha copiada."); } catch { }
        }

        void AbrirLocal(Grade g, string coluna)
        {
            if (g.CurrentRow == null) return;
            string c = Convert.ToString(g.CurrentRow.Cells[coluna].Value);
            if (Util.ArquivoExiste(c)) Abrir("explorer.exe", "/select,\"" + c + "\"");
        }

        void AbrirNoBloco(string arquivo) { Abrir("notepad.exe", "\"" + arquivo + "\""); }

        void AbrirPasta(string pasta)
        {
            try { Directory.CreateDirectory(pasta); } catch { }
            Abrir("explorer.exe", "\"" + pasta + "\"");
        }

        void Abrir(string arquivo) { Abrir(arquivo, null); }

        void Abrir(string exe, string args)
        {
            try
            {
                if (args == null) Process.Start(exe);
                else Process.Start(exe, args);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Caminhos.TituloJanela, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }
}
