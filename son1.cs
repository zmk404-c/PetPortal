using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PetPortal
{
    public partial class son1 : Form
    {
        //实例化一个随机数种子
        static Random suiji = new Random();
        // 就是那只宠物图片，先放个空的，等下再读
        private Image j = null;
        // 待机动画的那一串图，按顺序排好
        private Image[] idleFrames = null;
        // 现在播到第几帧了
        private int idleIndex = 0;
        // 播动画用的定时器
        private System.Windows.Forms.Timer idleTimer = null;
        // 记一下鼠标点下去的时候点在图片的哪个位置 
        private Point jisuan;
        // 鼠标是不是按着没松
        private bool dianji = false;
        // 是不是正在往下掉
        private bool isFalling = false;
        // 现在掉多快了 
        private int fallSpeed = 0;
        //创建一个处理点击时间的变量
        // 记录最后一次和宠物交互（按下/拖动/松手）的时间，用于空闲检测
        private DateTime lastInteractTime = DateTime.Now;
        // 空闲检测定时器：桌宠窗口经常不激活，靠焦点事件不可靠，用这个兜底
        private System.Windows.Forms.Timer idleCheckTimer = null;
        // 是否正在随机移动，防止空闲检测和 Deactivate 同时触发
        private bool isRoaming = false;
        //声明一个字符串变量来存储待机动作的路径
        private string daiji;
        // 这个抄来的 作用是让窗口能透明
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00080000;
                return cp;
            }
        }

        public son1()
        {
            InitializeComponent();
            this.FormBorderStyle = FormBorderStyle.None;
            // 用这种紫红色当底色 然后把它设成透明色
            this.BackColor = Color.Fuchsia;
            this.TransparencyKey = Color.Fuchsia;
            // 开双缓冲
            this.DoubleBuffered = true;
            //自定义位置
            this.StartPosition = FormStartPosition.Manual;

            // 先试着把待机动画那一串图读进来
            LoadIdleFrames();

            if (j == null)
            {
                LoadSingleImage();
            }

            idleTimer = new System.Windows.Forms.Timer();
            idleTimer.Interval = 120;
            idleTimer.Tick += IdleTimer_Tick;
            idleTimer.Start();

            // 焦点事件作为补充（窗口真的激活过再失焦时也能触发）
            this.Deactivate += son1_GotFocus;

            // 【新增】空闲检测兜底：每 1 秒检查一次，空闲够久就让它自己走动
            idleCheckTimer = new System.Windows.Forms.Timer();
            idleCheckTimer.Interval = 1000;
            idleCheckTimer.Tick += IdleCheckTimer_Tick;
            idleCheckTimer.Start();

            //永远在最上面
            this.TopMost = true;
            //一旦最小化立刻弹回 解决了父窗口一旦最小化子窗口也会跟着最小化的问题
            
        }

        //写一个读图的函数  
        private void duqv(string lujing)
        {
            try
            {

                string folder = lujing;
                List<Image> list = new List<Image>();

                // 从 000 
                for (int i = 0; i <= 99; i++)
                {
                    //  查找图片
                    string p = Path.Combine(folder, i.ToString("000") + ".png");
                    if (!File.Exists(p))
                    {
                        break; // 找不到就跳出循环
                    }
                    // 方便随时换素材
                    using (FileStream fs = new FileStream(p, FileMode.Open, FileAccess.Read))
                    {
                        list.Add(Image.FromStream(fs));
                    }
                }

                // 如果读到了图，就存起来
                if (list.Count > 0)
                {
                    idleFrames = list.ToArray();
                    idleIndex = 0;              // 【新增】换动作时从第一帧重新开始，避免帧号越界/错位
                    j = idleFrames[0];          // 先显示第一帧
                    this.ClientSize = j.Size;   // 窗口大小按第一帧的尺寸来
                }
                else
                {
                    // 【新增】路径不对时给个提示，方便排查（VS 输出窗口能看到）
                    System.Diagnostics.Debug.WriteLine("没找到帧图：" + lujing);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("待机动画加载失败: " + ex.Message);
            }
        }

        // 去文件夹里把待机的那一串图按顺序捡回来
        private static string GetAnimationFolder(string action)
        {
            return Path.Combine(
                Application.StartupPath,
                "桌宠PNG素材",
                "动作PNG_逐帧",
                "01_柴犬",
                action);
        }

        private void LoadIdleFrames()
        {
            duqv(GetAnimationFolder("待机"));
        }

        //  找不到帧图的时候当兜底
        private void LoadSingleImage()
        {
            try
            {
                // 【修改】兜底图应该是程序目录下的一个文件，而不是文件夹
                string imagePath = Path.Combine(Application.StartupPath, "pet.png");
                if (File.Exists(imagePath))
                {
                    using (FileStream fs = new FileStream(imagePath, FileMode.Open, FileAccess.Read))
                    {
                        j = Image.FromStream(fs);
                    }
                    this.ClientSize = j.Size;
                }
                else
                {
                    MessageBox.Show("找不到 pet.png，请联系开发者");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("图片加载失败: " + ex.Message);
            }
        }

        // 定时器一到点就切下一帧
        private void IdleTimer_Tick(object sender, EventArgs e)
        {
            // 正在拖或者正在掉的时候就先别播，等它落地再动
            if (dianji || isFalling) return;
            if (idleFrames == null || idleFrames.Length == 0) return;

            idleIndex++;
            if (idleIndex >= idleFrames.Length) idleIndex = 0;  // 播完一轮绕回第一帧
            j = idleFrames[idleIndex];
            this.Invalidate();  // 喊窗口重画一下 切到新的一帧
        }

        // 画图的地方，窗口一刷新就往上面糊图片
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (j != null)
            {
                // 这两句是让缩放和边缘好看点，不然锯齿很明显
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                // 铺满整个窗口
                e.Graphics.DrawImage(j, 0, 0, this.Width, this.Height);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                // 一按住就先别掉了，不然拖着拖着往下坠很怪
                isFalling = false;
                dianji = true;
                // 记下点的是图片里哪个点 
                jisuan = new Point(-e.X, -e.Y);
                lastInteractTime = DateTime.Now;   // 【新增】记录交互时间
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dianji)
            {
                // 跟着鼠标走，加回刚才记的偏移，这样拖起来不会跳
                Point zhangtie = Control.MousePosition;
                zhangtie.Offset(jisuan.X, jisuan.Y);
                this.Location = zhangtie;
                lastInteractTime = DateTime.Now;    
            }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left)
            {
                // 松手了
                dianji = false;

                // 松手就开始往下掉
                StartFalling();

                lastInteractTime = DateTime.Now;    
            }
        }

        // 往下掉，越掉越快，直到踩到屏幕底
        private async void StartFalling()
        {
            // 已经在掉了就别再来一遍
            if (isFalling) return;
            if (this.IsDisposed || !this.Visible || !this.IsHandleCreated) return;

            // 拿一下当前屏幕能用的底边，任务栏那块不算
            int screenBottom = Screen.FromControl(this).WorkingArea.Bottom;

            // 已经在最底下了就不用掉了
            if (this.Bounds.Bottom >= screenBottom) return;

            isFalling = true;
            fallSpeed = 0; // 速度从头开始攒

            while (isFalling &&
                   !this.IsDisposed &&
                   this.Visible &&
                   this.IsHandleCreated &&
                   this.Bounds.Bottom < screenBottom)
            {
                fallSpeed += 1; // 每帧都快一点，假装是重力
                int nextTop = this.Top + fallSpeed;

                if (nextTop + this.Height >= screenBottom)
                {
                    // 到底了，贴住底边，别再往下钻了
                    this.Top = screenBottom - this.Height;
                    isFalling = false;  // 落地了，待机动画自己就接着播了
                }
                else
                {
                    this.Top = nextTop;
                }
                // 睡个16毫秒，差不多60帧，看着顺滑
                await Task.Delay(16);
            }
        }
        // 关窗口的时候把定时器收一下 
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (idleTimer != null)
            {
                idleTimer.Stop();
                idleTimer.Dispose();
            }
            // 【新增】把空闲检测定时器也收掉
            if (idleCheckTimer != null)
            {
                idleCheckTimer.Stop();
                idleCheckTimer.Dispose();
            }
        }
        // 窗体加载，暂时没啥要干的，空着
        private void son1_Load(object sender, EventArgs e) 
        {
            StartFalling();
        }
        // 空闲检测：距离上次交互超过 5 秒、且当前不在拖/掉/闲逛中，就让它自己走动    （ai给的 不敢删）
        private void IdleCheckTimer_Tick(object sender, EventArgs e)
        {
            if (dianji || isFalling || isRoaming) return;
            if (!this.Visible || this.IsDisposed) return;
            if ((DateTime.Now - lastInteractTime).TotalSeconds < 5) return;
            son1_GotFocus(this, EventArgs.Empty);
        }

        //写一个函数 如果失去焦点 那么有概率随机移动
        private async void son1_GotFocus(object sender, EventArgs e)
        {
            if (isRoaming) return;
            if (this.IsDisposed || !this.Visible || !this.IsHandleCreated) return;

            isRoaming = true;
            try
            {
                await Task.Delay(3000);

                // 每秒独立决定一次是否走动，避免一次未抽中就整段时间不动
                for (int i = 0; i < 10; i++)
                {
                    if (dianji || this.IsDisposed || !this.Visible || !this.IsHandleCreated)
                        return;
                    //副驾驶改的 优点看不懂 先这样把
                    if (suiji.Next(100) < 33)
                    {
                        Rectangle workingArea = Screen.FromControl(this).WorkingArea;
                        int leftLimit = workingArea.Left;
                        int rightLimit = Math.Max(leftLimit, workingArea.Right - this.Width);
                        int direction = suiji.Next(2) == 0 ? -1 : 1;

                        if (direction < 0 && this.Left <= leftLimit)
                            direction = 1;
                        else if (direction > 0 && this.Left >= rightLimit)
                            direction = -1;

                        string walkFolder = GetAnimationFolder(
                            direction > 0 ? "走路" : "走路 反方向");
                        daiji = GetAnimationFolder(
                            direction > 0 ? "待机" : "待机 反方向");
                        // 步行和待机素材按同一方向成对切换。
                        duqv(walkFolder);

                        for (int step = 0; step < 10; step++)
                        {
                            if (dianji || this.IsDisposed || !this.Visible || !this.IsHandleCreated)
                                return;

                            int nextLeft = this.Left + direction * 5;
                            if (nextLeft < leftLimit || nextLeft > rightLimit)
                                break;

                            this.Left = nextLeft;
                            await Task.Delay(100);
                        }

                        if (!this.IsDisposed && this.Visible && this.IsHandleCreated)
                        {
                            duqv(daiji);
                        }
                    }
                    else
                    {
                        await Task.Delay(1000);
                    }
                }
            }
            finally
            {
                if (!this.IsDisposed && this.Visible && this.IsHandleCreated)
                {
                    duqv(GetAnimationFolder("待机"));
                }

                isRoaming = false;
                lastInteractTime = DateTime.Now;
            }
        }
    }
}