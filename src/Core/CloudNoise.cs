using System;
namespace VFXReconfigured.Core
{
    // VFX Reconfigured 1.2.2: the blast cloud's noise, a tileable 3D volume (Size^3 voxels, RGBA bytes) made once and
    // sampled with wrap-around trilinear filtering (a Texture3D in the game, Sample() in tools/CloudPreview):
    //  R: gradient (Perlin) noise, 3 octaves (4, 8, 16 cells across the tile): the cloud's large shapes;
    //  G, B, A: inverted Worley noise (billows: 1 at a cell's feature point, falling off) with 4, 8 and 16 cells, each
    //     with a little of the next one up: the cauliflower puffs at three scales.
    public static class CloudNoise
    {
        public const int Size=64;
        static byte[] cached;
        static readonly object gate=new object();
        // (made once: about a second, so the game starts it on a worker thread when a flight loads, Prewarm)
        public static byte[] Volume { get { lock(gate) { if(cached==null) cached=Generate(Size); return cached; } } }
        public static bool Ready { get { lock(gate) return cached!=null; } }
        public static void Prewarm() { System.Threading.ThreadPool.QueueUserWorkItem(_=>{ try { var v=Volume; } catch { } }); }

        public static byte[] Generate(int n)
        {
            var data=new byte[n*n*n*4];
            var w4=new Worley(4,11); var w8=new Worley(8,23); var w16=new Worley(16,37); var w32=new Worley(32,51);
            for(int z=0;z<n;z++)
                for(int y=0;y<n;y++)
                    for(int x=0;x<n;x++)
                    {
                        double u=(x+0.5)/n, v=(y+0.5)/n, w=(z+0.5)/n;
                        double p=0.5*Perlin(u,v,w,4,3)+0.3*Perlin(u,v,w,8,5)+0.2*Perlin(u,v,w,16,7);   // about -0.7..0.7
                        double a=w4.Billow(u,v,w), b=w8.Billow(u,v,w), c=w16.Billow(u,v,w), d=w32.Billow(u,v,w);
                        int i=((z*n+y)*n+x)*4;
                        data[i]=B(0.5+0.75*p);
                        data[i+1]=B(0.7*a+0.3*b);
                        data[i+2]=B(0.7*b+0.3*c);
                        data[i+3]=B(0.7*c+0.3*d);
                    }
            return data;
        }
        static byte B(double v) { return (byte)Math.Round(Numbers.Clamp(v,0,1)*255); }

        // Trilinear, wrapping (as the game's Texture3D with Repeat and Bilinear): 0..1 per channel.
        public static void Sample(byte[] vol,int n,double x,double y,double z,out float r,out float g,out float b,out float a)
        {
            x=x*n-0.5; y=y*n-0.5; z=z*n-0.5;
            int x0=(int)Math.Floor(x), y0=(int)Math.Floor(y), z0=(int)Math.Floor(z);
            float fx=(float)(x-x0), fy=(float)(y-y0), fz=(float)(z-z0);
            r=g=b=a=0;
            for(int k=0;k<8;k++)
            {
                int dx=k&1, dy=(k>>1)&1, dz=(k>>2)&1;
                float wgt=(dx==1?fx:1-fx)*(dy==1?fy:1-fy)*(dz==1?fz:1-fz);
                int i=((Wrap(z0+dz,n)*n+Wrap(y0+dy,n))*n+Wrap(x0+dx,n))*4;
                r+=wgt*vol[i]; g+=wgt*vol[i+1]; b+=wgt*vol[i+2]; a+=wgt*vol[i+3];
            }
            r/=255; g/=255; b/=255; a/=255;
        }
        static int Wrap(int i,int n) { i%=n; return i<0?i+n:i; }

        static uint Hash(int x,int y,int z,int seed)
        {
            unchecked
            {
                uint h=(uint)(x*374761393+y*668265263+z*1274126177+seed*144665);
                h=(h^(h>>13))*1274126177u; return h^(h>>16);
            }
        }
        static double Unit(uint h) { return (h&0xFFFFFF)/16777216.0; }

        // Tileable gradient noise with `cells` lattice cells across 0..1.
        static double Perlin(double u,double v,double w,int cells,int seed)
        {
            double x=u*cells, y=v*cells, z=w*cells;
            int x0=(int)Math.Floor(x), y0=(int)Math.Floor(y), z0=(int)Math.Floor(z);
            double fx=x-x0, fy=y-y0, fz=z-z0;
            double sx=Fade(fx), sy=Fade(fy), sz=Fade(fz), s=0;
            for(int k=0;k<8;k++)
            {
                int dx=k&1, dy=(k>>1)&1, dz=(k>>2)&1;
                uint h=Hash(Wrap(x0+dx,cells),Wrap(y0+dy,cells),Wrap(z0+dz,cells),seed);
                double gx=Unit(h)*2-1, gy=Unit(h*2654435761u)*2-1, gz=Unit(h*2246822519u)*2-1;
                double len=Math.Sqrt(gx*gx+gy*gy+gz*gz)+1e-9;
                double dot=(gx*(fx-dx)+gy*(fy-dy)+gz*(fz-dz))/len;
                s+=dot*(dx==1?sx:1-sx)*(dy==1?sy:1-sy)*(dz==1?sz:1-sz);
            }
            return s;
        }
        static double Fade(double t) { return t*t*t*(t*(t*6-15)+10); }

        sealed class Worley
        {
            readonly int cells; readonly double[] px, py, pz;
            public Worley(int cells,int seed)
            {
                this.cells=cells; int c3=cells*cells*cells;
                px=new double[c3]; py=new double[c3]; pz=new double[c3];
                for(int i=0;i<c3;i++)
                {
                    uint h=Hash(i,i*7+1,i*13+2,seed);
                    px[i]=Unit(h); py[i]=Unit(h*2654435761u); pz[i]=Unit(h*2246822519u);
                }
            }
            public double Billow(double u,double v,double w)
            {
                double x=u*cells, y=v*cells, z=w*cells;
                int x0=(int)Math.Floor(x), y0=(int)Math.Floor(y), z0=(int)Math.Floor(z);
                double best=9;
                for(int dz=-1;dz<=1;dz++) for(int dy=-1;dy<=1;dy++) for(int dx=-1;dx<=1;dx++)
                {
                    int cx=x0+dx, cy=y0+dy, cz=z0+dz;
                    int i=(Wrap(cz,cells)*cells+Wrap(cy,cells))*cells+Wrap(cx,cells);
                    double ex=cx+px[i]-x, ey=cy+py[i]-y, ez=cz+pz[i]-z;
                    double d=ex*ex+ey*ey+ez*ez;
                    if(d<best) best=d;
                }
                return Numbers.Clamp(1-Math.Sqrt(best)*1.1,0,1);
            }
        }
    }
}
