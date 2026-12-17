using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace MidwayAtlas {
    // A single worker owns this D3D11 device and its immediate context. The
    // caller checks the game identity before and after TryRead. Never duplicate
    // a larger display to crop out a window. Only accept an exact monitor match.
    internal sealed class ShuffleDuplication : IDisposable {
        const int WaitTimeout=unchecked((int)0x887A0027), NotFound=unchecked((int)0x887A0002);
        const uint Bgra8=87, Staging=3, CpuRead=0x20000;
        static readonly Guid FactoryId=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        static readonly Guid OutputId=new Guid("00cddea8-939b-4b83-a340-a685226666cc");
        static readonly Guid TextureId=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        IntPtr output,device,context,duplication,staging;
        Size stagingSize;
        Rectangle screen;
        bool disposed;
        internal string State { get; private set; }
        GetOutputDesc describeOutput;
        NextFrame acquire;
        EndFrame releaseFrame;
        CreateTexture createTexture;
        CopyRegion copyRegion;
        MapTexture map;
        UnmapTexture unmap;

        // These delegates use the public SDK interfaces in dxgi.h, dxgi1_2.h
        // and d3d11.h. Slots include the inherited IUnknown/IDXGIObject methods.
        static T Method<T>(IntPtr self,int index) where T:class {
            IntPtr table=Marshal.ReadIntPtr(self);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(
                Marshal.ReadIntPtr(table,index*IntPtr.Size),typeof(T));
        }
        static void Drop(ref IntPtr value) {
            IntPtr owned=value;value=IntPtr.Zero;
            if(owned!=IntPtr.Zero)Marshal.Release(owned);
        }
        static bool Matches(OutputDesc desc,Rectangle area,IntPtr monitor) {
            return desc.Attached!=0 && desc.Rotation==1 && desc.Monitor==monitor &&
                desc.Left==area.Left && desc.Top==area.Top &&
                desc.Right==area.Right && desc.Bottom==area.Bottom;
        }

        bool Open(Rectangle area,IntPtr monitor,IntPtr window) {
            State="初始化";
            Guid iid=FactoryId;
            IntPtr factory=IntPtr.Zero,adapter=IntPtr.Zero,basic=IntPtr.Zero;
            try {
                if(CreateDXGIFactory1(ref iid,out factory)<0 || factory==IntPtr.Zero)return false;
                var adapters=Method<Enumerate>(factory,12); // IDXGIFactory1::EnumAdapters1
                State="显示器";
                for(uint i=0;i<64;i++) {
                    if(adapters(factory,i,out adapter)<0 || adapter==IntPtr.Zero)return false;
                    var outputs=Method<Enumerate>(adapter,7); // IDXGIAdapter::EnumOutputs
                    for(uint j=0;j<64;j++) {
                        int hr=outputs(adapter,j,out basic);
                        if(hr==NotFound)break;
                        if(hr<0 || basic==IntPtr.Zero)return false;
                        try {
                            OutputDesc desc;
                            if(Method<GetOutputDesc>(basic,7)(basic,out desc)<0 ||
                               !Matches(desc,area,monitor))continue;
                            iid=OutputId;
                            State="输出接口";
                            if(Marshal.QueryInterface(basic,ref iid,out output)<0 || output==IntPtr.Zero)
                                return false;
                            // Explicit adapter requires D3D_DRIVER_TYPE_UNKNOWN.
                            uint level;
                            State="设备";
                            if(D3D11CreateDevice(adapter,0,IntPtr.Zero,0x20,IntPtr.Zero,0,7,
                                                 out device,out level,out context)<0 ||
                               device==IntPtr.Zero || context==IntPtr.Zero)return false;
                            screen=area;describeOutput=Method<GetOutputDesc>(output,7);
                            if(!StillFullScreen(window,monitor))return false;
                            int status=Method<DuplicateOutput>(output,22)(output,device,out duplication);
                            State=status<0?status.ToString("X8"):"复制";
                            if(status<0 ||
                               duplication==IntPtr.Zero)return false;
                            acquire=Method<NextFrame>(duplication,8);
                            releaseFrame=Method<EndFrame>(duplication,14);
                            createTexture=Method<CreateTexture>(device,5);
                            copyRegion=Method<CopyRegion>(context,46);
                            map=Method<MapTexture>(context,14);
                            unmap=Method<UnmapTexture>(context,15);
                            return true;
                        } finally {Drop(ref basic);}
                    }
                    Drop(ref adapter);
                }
                return false;
            } finally {Drop(ref basic);Drop(ref adapter);Drop(ref factory);}
        }

        bool StillFullScreen(IntPtr window,IntPtr monitor) {
            OutputDesc desc;Rect bounds;Point origin=Point.Empty;
            return GetForegroundWindow()==window && GetClientRect(window,out bounds) &&
                bounds.Right-bounds.Left==screen.Width && bounds.Bottom-bounds.Top==screen.Height &&
                ClientToScreen(window,ref origin) && origin==screen.Location &&
                describeOutput(output,out desc)>=0 && Matches(desc,screen,monitor);
        }

        bool Copy(IntPtr texture,ShuffleCapture.BoardSample sample,byte[] pixels) {
            State="纹理";
            TextureDesc desc;
            Method<GetTextureDesc>(texture,10)(texture,out desc); // ID3D11Texture2D::GetDesc
            if(desc.Width!=screen.Width || desc.Height!=screen.Height || desc.Format!=Bgra8 ||
               desc.SampleCount!=1 || desc.ArraySize!=1 || desc.MipLevels!=1)return false;
            Rectangle src=sample.Source;
            if(staging==IntPtr.Zero || stagingSize!=src.Size) {
                Drop(ref staging);
                State="缓冲区";
                desc=new TextureDesc {Width=(uint)src.Width,Height=(uint)src.Height,
                    ArraySize=1,MipLevels=1,Format=Bgra8,SampleCount=1,Usage=Staging,CpuAccess=CpuRead};
                if(createTexture(device,ref desc,IntPtr.Zero,out staging)<0 || staging==IntPtr.Zero)return false;
                stagingSize=src.Size;
            }
            // Only the requested on-screen region is transferred to CPU memory.
            Box box=new Box {Left=(uint)src.Left,Top=(uint)src.Top,
                Right=(uint)src.Right,Bottom=(uint)src.Bottom,Back=1};
            copyRegion(context,staging,0,0,0,0,texture,0,ref box);
            Mapped data;
            State="行距";
            if(map(context,staging,0,1,0,out data)<0)return false;
            try {
                if(data.Address==IntPtr.Zero || data.Pitch<src.Width*4 ||
                   (long)data.Pitch*src.Height>int.MaxValue)return false;
                sample.Copy(data.Address,pixels,(int)data.Pitch);
                return true;
            } finally {unmap(context,staging,0);}
        }

        bool Read(Rectangle area,ShuffleCapture.BoardSample sample,byte[] pixels,ref bool timeout) {
            if(area.Width<=0 || area.Height<=0 || sample==null || pixels==null ||
               sample.Full!=area.Size || sample.Source.Width<1 || sample.Source.Height<1 ||
               !new Rectangle(Point.Empty,area.Size).Contains(sample.Source) ||
               !new Rectangle(Point.Empty,sample.Scaled).Contains(sample.Target) ||
               (long)sample.Scaled.Width*sample.Scaled.Height*4>pixels.Length)return false;
            IntPtr window=GetForegroundWindow();
            if(window==IntPtr.Zero)return false;
            IntPtr monitor=MonitorFromWindow(window,0);
            if(monitor==IntPtr.Zero)return false;
            if(duplication==IntPtr.Zero && !Open(area,monitor,window))return false;
            if(area!=screen || !StillFullScreen(window,monitor))return false;
            IntPtr resource=IntPtr.Zero,texture=IntPtr.Zero;
            FrameInfo frame;
            int result=acquire(duplication,20,out frame,out resource);
            State=result<0?result.ToString("X8"):"新帧";
            if(result<0) {
                Drop(ref resource);
                timeout=result==WaitTimeout;
                return false;
            }
            bool ok=false;
            try {
                // A cursor update can wake AcquireNextFrame without a new image.
                if(resource==IntPtr.Zero){State="空帧";return false;}
                if(!StillFullScreen(window,monitor)){State="显示切换";return false;}
                // DXGI has already blanked any masked regions. Consume the
                // supplied pixels as-is, including black areas, without
                // switching to another API on account of protected content.
                if(frame.LastPresent==0){State="指针";timeout=true;}
                else {
                    Guid iid=TextureId;
                    State="图像接口";
                    ok=Marshal.QueryInterface(resource,ref iid,out texture)>=0 && texture!=IntPtr.Zero &&
                        Copy(texture,sample,pixels);
                }
            } finally {
                Drop(ref texture);Drop(ref resource);
                if(releaseFrame(duplication)<0){ok=false;timeout=false;}
            }
            return ok;
        }

        // Timeout is transient and never means the old frame can be reused.
        internal bool TryRead(Rectangle area,ShuffleCapture.BoardSample sample,byte[] pixels,out bool timeout) {
            timeout=false;
            if(disposed)return false;
            try {
                if(Read(area,sample,pixels,ref timeout))return true;
            } catch(DllNotFoundException) {timeout=false;}
              catch(EntryPointNotFoundException) {timeout=false;}
              catch(COMException) {timeout=false;}
            if(!timeout)Close();
            return false;
        }
        void Close() {
            Drop(ref staging);Drop(ref duplication);Drop(ref output);
            Drop(ref context);Drop(ref device);
            screen=Rectangle.Empty;stagingSize=Size.Empty;
        }
        public void Dispose() {
            if(disposed)return;
            disposed=true;Close();GC.SuppressFinalize(this);
        }
        ~ShuffleDuplication() {Close();}

        [StructLayout(LayoutKind.Sequential,Size=64)] struct Name32 {} // WCHAR[32]
        [StructLayout(LayoutKind.Sequential)] struct OutputDesc {
            internal Name32 Name;
            internal int Left,Top,Right,Bottom,Attached,Rotation;
            internal IntPtr Monitor;
        }
        [StructLayout(LayoutKind.Sequential)] struct Rect {internal int Left,Top,Right,Bottom;}
        [StructLayout(LayoutKind.Sequential)] struct TextureDesc {
            internal uint Width,Height,MipLevels,ArraySize,Format,SampleCount,SampleQuality,
                Usage,BindFlags,CpuAccess,MiscFlags;
        }
        [StructLayout(LayoutKind.Sequential)] struct FrameInfo {
            internal long LastPresent,LastMouse;
            internal uint Accumulated,Coalesced,Protected;
            internal int CursorX,CursorY,CursorVisible;
            internal uint MetadataBytes,ShapeBytes;
        }
        [StructLayout(LayoutKind.Sequential)] struct Box {internal uint Left,Top,Front,Right,Bottom,Back;}
        [StructLayout(LayoutKind.Sequential)] struct Mapped {
            internal IntPtr Address;
            internal uint Pitch,DepthPitch;
        }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out Rect rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr window,ref Point point);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("dxgi.dll",ExactSpelling=true)] static extern int CreateDXGIFactory1(ref Guid iid,out IntPtr factory);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("d3d11.dll",ExactSpelling=true)] static extern int D3D11CreateDevice(IntPtr adapter,
            int type,IntPtr software,uint flags,IntPtr levels,uint count,uint version,
            out IntPtr device,out uint level,out IntPtr context);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int Enumerate(IntPtr self,uint index,out IntPtr item);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int GetOutputDesc(IntPtr self,out OutputDesc desc);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int DuplicateOutput(IntPtr self,IntPtr device,out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int NextFrame(IntPtr self,uint wait,out FrameInfo info,out IntPtr resource);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int EndFrame(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateTexture(IntPtr self,ref TextureDesc desc,IntPtr data,out IntPtr texture);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void GetTextureDesc(IntPtr self,out TextureDesc desc);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void CopyRegion(IntPtr self,IntPtr dst,uint level,uint x,uint y,uint z,
            IntPtr source,uint sourceLevel,ref Box box);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int MapTexture(IntPtr self,IntPtr texture,uint level,uint mode,uint flags,out Mapped data);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void UnmapTexture(IntPtr self,IntPtr texture,uint level);
    }
}
