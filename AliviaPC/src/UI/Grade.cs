// EasyT.I - AliviaPC - grade (DataGridView) com caixa de seleção e cores por nível
using System;
using System.Drawing;
using System.Windows.Forms;
using EasyTI.AliviaPC.Nucleo;

namespace EasyTI.AliviaPC.UI
{
    public class Grade : DataGridView
    {
        public static readonly Color CorAlto = Color.FromArgb(253, 226, 226);
        public static readonly Color CorMedio = Color.FromArgb(255, 243, 205);
        public static readonly Color CorPreservado = Color.FromArgb(226, 240, 226);
        public static readonly Color CorBloqueado = Color.FromArgb(240, 240, 240);

        public Grade(bool comSelecao)
        {
            Dock = DockStyle.Fill;
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            AllowUserToResizeRows = false;
            RowHeadersVisible = false;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            MultiSelect = true;
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            BackgroundColor = SystemColors.Window;
            BorderStyle = BorderStyle.None;
            EditMode = DataGridViewEditMode.EditOnEnter;
            DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            if (comSelecao)
            {
                DataGridViewCheckBoxColumn c = new DataGridViewCheckBoxColumn();
                c.Name = "Sel"; c.HeaderText = ""; c.Width = 26; c.Frozen = true;
                c.SortMode = DataGridViewColumnSortMode.Automatic;
                Columns.Add(c);
            }
            // marca/desmarca na hora (sem esperar sair da célula)
            CurrentCellDirtyStateChanged += delegate(object s, EventArgs e)
            {
                if (IsCurrentCellDirty && CurrentCell is DataGridViewCheckBoxCell) CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            DataError += delegate(object s, DataGridViewDataErrorEventArgs e) { e.ThrowException = false; };
        }

        public DataGridViewColumn Texto(string nome, string titulo, int largura)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.Name = nome; c.HeaderText = titulo; c.Width = largura; c.ReadOnly = true;
            c.SortMode = DataGridViewColumnSortMode.Automatic;
            Columns.Add(c);
            return c;
        }

        /// <summary>Coluna numérica: o valor fica como número (ordena certo) e é exibido com o formato.</summary>
        public DataGridViewColumn Numero(string nome, string titulo, int largura, string formato)
        {
            DataGridViewColumn c = Texto(nome, titulo, largura);
            c.DefaultCellStyle.Format = formato;
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            c.ValueType = typeof(double);
            return c;
        }

        public void Preencher(DataGridViewColumn ultima)
        {
            ultima.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            ultima.MinimumWidth = 150;
        }

        /// <summary>Cor da linha e trava da caixa de seleção para itens em que não se pode agir.</summary>
        public static void Estilizar(DataGridViewRow row, ItemAvaliado it, bool bloqueado)
        {
            Color cor = it.Preservado ? CorPreservado : bloqueado ? CorBloqueado :
                        it.Nivel == Nivel.Alto ? CorAlto : it.Nivel == Nivel.Medio ? CorMedio : Color.Empty;
            if (cor != Color.Empty) row.DefaultCellStyle.BackColor = cor;
            if (bloqueado && row.Cells.Count > 0 && row.Cells[0] is DataGridViewCheckBoxCell)
            {
                row.Cells[0].Value = false;
                row.Cells[0].ReadOnly = true;
            }
        }

        public static bool Marcado(DataGridViewRow r)
        {
            object v = r.Cells["Sel"].Value;
            return v is bool && (bool)v;
        }
    }
}
