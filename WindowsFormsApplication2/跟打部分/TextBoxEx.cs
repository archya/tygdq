using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WindowsFormsApplication2
{
    /**/
    /// <summary>
    /// 可以执行多步撤消操作的TextBox
    /// </summary>
    public partial class TextBoxEx : TextBox
    {
        // 右内边距（像素）。EDIT 折行用的是字体真实字符宽（15.75pt 下约 21px），
        // 而 TextRenderer.MeasureText("中") 返回 33px（含 GDI 度量附加量）。原先按
        // 2 个字设 66px，屏幕上实际是 3 个字宽的空白；再叠加 17px 的垂直滚动条，
        // 看起来就有 3~4 个字宽。换行误差的真正根因（控件被布局撑到 847px）已由
        // 下面的 SetBoundsCore 修好，独立探测也证实裸 EDIT 折行精确（delta=0），
        // 因此这里设为 0：右侧只剩垂直滚动条本身的约 17px（<1 个真实字宽）。
        // wParam 只带 EC_RIGHTMARGIN，左边距保持控件默认，文字起点不变。
        private const int EM_SETMARGINS = 0x00D3;
        private const int EC_RIGHTMARGIN = 0x0002;
        private const int 折行右边距像素 = 0; //单位为像素；调大则折行更早，0=不设内边距

        [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            应用折行右边距();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            应用折行右边距(); //设置窗口会直接赋 Font，需按新字体重算
        }

        private void 应用折行右边距()
        {
            if (!IsHandleCreated || !Multiline || !WordWrap || Font == null)
                return;
            int right = 折行右边距像素;
            // lParam 低 16 位=左边距（wParam 未含 EC_LEFTMARGIN，被忽略），高 16 位=右边距
            int lParam = unchecked((int)((uint)right << 16));
            SendMessage(Handle, EM_SETMARGINS, new IntPtr(EC_RIGHTMARGIN), new IntPtr(lParam));
        }

        // 窗口尺寸恢复时（FormType 构造函数多次改 Size / SplitterDistance），嵌套
        // SplitContainer 的 Panel 内 Anchor=L|R|T|B 会累积误差，把本控件撑到比父容器
        // 宽 245px（实测 847 vs 602）。EDIT 按 830px 客户区折行，折行点落在可视区
        // 之外，看起来就是「超出宽度几个字才换行」。SetBoundsCore 是所有 Bounds
        // 修改的唯一入口，在这里设宽度上限最彻底，且不影响高度与位置。
        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
        {
            Control p = this.Parent;
            if (p != null)
            {
                int avail = p.ClientSize.Width - x;
                if (avail > 32 && width > avail)
                {
                    width = avail;
                }
            }
            base.SetBoundsCore(x, y, width, height, specified);
        }

        //Undo/Redo members
        private List<UndoRedoInfo> mUndoList = new List<UndoRedoInfo>();
        private Stack<UndoRedoInfo> mRedoStack = new Stack<UndoRedoInfo>();
        private bool mIsUndo = false;
        private UndoRedoInfo mLastInfo = new UndoRedoInfo("", 0);
        private int mMaxUndoRedoSteps = 50;
        /**/
        /// <summary>
        /// The on text changed overrided.
        /// </summary>
        /// <param name="e"></param>
        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            if (!mIsUndo)
            {
                mRedoStack.Clear();
                mUndoList.Insert(0, mLastInfo);
                this.LimitUndo();
                mLastInfo = new UndoRedoInfo(Text, SelectionStart);
            }
            //Invalidate();
        }
        /**/
        /// <summary>
        /// 设置和获取撤消操作允许的最大步数
        /// </summary>
        public int MaxUndoRedoSteps
        {
            set { mMaxUndoRedoSteps = value; }
            get { return mMaxUndoRedoSteps; }
        }
        /**/
        /// <summary>
        /// 清空Undo、Redo操作信息
        /// </summary>
        public void ClearUndoAndRedo()
        {
            mUndoList.Clear();
            mRedoStack.Clear();
        }
        /**/
        /// <summary>
        /// 判断是否可以进行Undo操作
        /// </summary>
        public new bool CanUndo
        {
            get { return mUndoList.Count > 0 && this.TextLength > 0 && this.TextLength < Glob.TextLen; }
        }
        /**/
        /// <summary>
        /// 判断是否可以进行Redo操作
        /// </summary>
        public bool CanRedo
        {
            get { return mRedoStack.Count > 0; }
        }
        /**/
        /// <summary>
        /// 撤消操作
        /// </summary>
        public new void Undo()
        {
            if (!CanUndo)
                return;
            mIsUndo = true;
            mRedoStack.Push(new UndoRedoInfo(Text, SelectionStart));
            UndoRedoInfo info = (UndoRedoInfo)mUndoList[0];
            mUndoList.RemoveAt(0);
            Text = info.Text;
            SelectionStart = info.CursorLocation;
            ScrollToCaret();
            mLastInfo = info;
            mIsUndo = false;
        }
        /**/
        /// <summary>
        /// 重复操作
        /// </summary>
        public void Redo()
        {
            if (!CanRedo)
                return;
            mIsUndo = true;
            mUndoList.Insert(0, new UndoRedoInfo(Text, SelectionStart));
            LimitUndo();
            UndoRedoInfo info = (UndoRedoInfo)mRedoStack.Pop();
            Text = info.Text;
            SelectionStart = info.CursorLocation;
            ScrollToCaret();
            mIsUndo = false;
        }
        private void LimitUndo()
        {
            while (mUndoList.Count > mMaxUndoRedoSteps)
            {
                mUndoList.RemoveAt(mMaxUndoRedoSteps);
            }
        }
        private class UndoRedoInfo
        {
            public UndoRedoInfo(string text, int cursorLoc)
            {
                Text = text;
                CursorLocation = cursorLoc;
            }
            public readonly int CursorLocation;
            public readonly string Text;
        }
    }
}
