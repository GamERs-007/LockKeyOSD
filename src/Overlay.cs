// Original implementation using a premultiplied-alpha layered window.
// The dimensions, font, alpha and screen offset are compatible with the
// documented/current G-Helper OSD observed by the user. No G-Helper assets used.
using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NumLockOSD {
internal sealed class Overlay : Form {
    private readonly Timer hideTimer;
    public Overlay() {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        hideTimer = new Timer { Interval=2000 };
        hideTimer.Tick += delegate { hideTimer.Stop(); Hide(); };
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get {
            CreateParams p = base.CreateParams;
            p.ExStyle |= 0x00080000 | 0x08000000 | 0x00000080 | 0x00000020;
            return p;
        }
    }
    [StructLayout(LayoutKind.Sequential)] struct POINT {
        public int X,Y; public POINT(int x,int y) {X=x;Y=y;}
    }
    [StructLayout(LayoutKind.Sequential)] struct SIZE {
        public int CX,CY; public SIZE(int w,int h) {CX=w;CY=h;}
    }
    [StructLayout(LayoutKind.Sequential, Pack=1)] struct BLEND {
        public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat;
    }
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFOHEADER {
        public uint Size; public int Width, Height; public ushort Planes, BitCount;
        public uint Compression, SizeImage; public int XPelsPerMeter, YPelsPerMeter;
        public uint ColorsUsed, ColorsImportant;
    }
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("user32.dll", SetLastError=true)]
    static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr dst, ref POINT location, ref SIZE size, IntPtr src, ref POINT srcPt, int key, ref BLEND blend, uint flags);

    public void ShowState(Keys key,bool enabled, Preferences prefs) {
        string text = Preferences.KeyName(key) + (enabled ? " On" : " Off");
        float scale = Preferences.Sizes[prefs.Size];
        int width = (int)Math.Round(Math.Max(300, 100 + text.Length * 22) * scale);
        int height = (int)Math.Round(100 * scale);
        Screen screen = Screen.FromPoint(Cursor.Position);
        Rectangle screenBounds = screen.Bounds;
        Rectangle work = screen.WorkingArea;
        // Match G-Helper's physical-pixel position: 300px below a 100px toast.
        int x = prefs.Position == 1 ? screenBounds.Left+(screenBounds.Width-width)/2 :
            prefs.Position == 2 ? work.Left+14 : work.Right-width-14;
        int y = prefs.Position == 1 ? screenBounds.Bottom-300-height : work.Bottom-14-height;
        y = Math.Max(screenBounds.Top,y);
        hideTimer.Stop();
        Bounds = new Rectangle(x,y,width,height);
        if (!Visible) Show();
        try {
            if (!PaintLayer(x,y,width,height,scale,key,text)) { Hide(); return; }
        } catch { Hide(); return; }
        hideTimer.Interval = Preferences.Durations[prefs.Duration];
        hideTimer.Start();
    }

    private bool PaintLayer(int x,int y,int width,int height,float scale,Keys key,string text) {
        IntPtr dc=IntPtr.Zero, mem=IntPtr.Zero, dib=IntPtr.Zero, old=IntPtr.Zero;
        try {
            dc=GetDC(IntPtr.Zero);
            if(dc==IntPtr.Zero) return false;
            mem=CreateCompatibleDC(dc);
            if(mem==IntPtr.Zero) return false;
            BITMAPINFOHEADER info=new BITMAPINFOHEADER {
                Size=(uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER)),Width=width,Height=-height,
                Planes=1,BitCount=32,Compression=0,SizeImage=(uint)(width*height*4)
            };
            IntPtr bits;
            dib=CreateDIBSection(dc,ref info,0,out bits,IntPtr.Zero,0);
            if(dib==IntPtr.Zero || bits==IntPtr.Zero) return false;
            old=SelectObject(mem,dib);
            if (old==IntPtr.Zero || old==new IntPtr(-1)) return false;
            using(var bitmap=new Bitmap(width,height,width*4,PixelFormat.Format32bppPArgb,bits))
            using(var g=Graphics.FromImage(bitmap))
            using(var black=new SolidBrush(Color.FromArgb(150,0,0,0)))
            using(var white=new SolidBrush(Color.White))
            using(var font=new Font("Segoe UI",36f,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var center=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center })
            using(var bg=Rounded(new RectangleF(0,0,width,height),10*scale))
            {
                // Background alpha is independent from the white text alpha.
                g.CompositingMode=CompositingMode.SourceCopy;
                g.Clear(Color.Transparent);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.FillPath(black,bg);
                g.CompositingMode=CompositingMode.SourceOver;
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.ScaleTransform(scale,scale);
                DrawKeycap(g,key);
                g.DrawString(text,font,white,new PointF(width/(2f*scale)+40,height/(2f*scale)),center);
                g.Flush();
            }
            var dst=new POINT(x,y);
            var src=new POINT(0,0);
            var size=new SIZE(width,height);
            var blend=new BLEND { BlendOp=0,BlendFlags=0,SourceConstantAlpha=255,AlphaFormat=1 };
            return UpdateLayeredWindow(Handle,dc,ref dst,ref size,mem,ref src,0,ref blend,2);
        } finally {
            if(old!=IntPtr.Zero && old!=new IntPtr(-1)) SelectObject(mem,old);
            if(dib!=IntPtr.Zero) DeleteObject(dib);
            if(mem!=IntPtr.Zero) DeleteDC(mem);
            if(dc!=IntPtr.Zero) ReleaseDC(IntPtr.Zero,dc);
        }
    }

    private static void DrawKeycap(Graphics g,Keys key) {
        // Original keycap drawing; white outline and short lock-key label.
        string glyph=key==Keys.NumLock ? "NUM" : key==Keys.CapsLock ? "CAPS" : "SCR";
        using(var line=new Pen(Color.White,3.8f))
        using(var keyShape=Rounded(new RectangleF(22,22,54,54),8))
        using(var font=new Font("Segoe UI",glyph.Length==4 ? 13f : 16f,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var center=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
        {
            g.DrawPath(line,keyShape);
            g.DrawString(glyph,font,Brushes.White,new RectangleF(23,30,52,36),center);
        }
    }
    private static GraphicsPath Rounded(RectangleF r,float radius) {
        float d=radius*2;
        var path=new GraphicsPath();
        path.AddArc(r.Left,r.Top,d,d,180,90);
        path.AddArc(r.Right-d,r.Top,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
        path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
        path.CloseFigure();
        return path;
    }
    protected override void Dispose(bool disposing) {
        if(disposing) { hideTimer.Stop();hideTimer.Dispose(); }
        base.Dispose(disposing);
    }
}
}
