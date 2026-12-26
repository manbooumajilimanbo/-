using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Shiyan
{
    // The transcription and recording path uses the same lossless mono format.
    [StructLayout(LayoutKind.Sequential, Pack=2)]
    internal struct SpeechFormat
    {
        public ushort Tag, Channels;
        public uint SampleRate, BytesPerSecond;
        public ushort Align, Bits, Extra;
        public static SpeechFormat Mono16()
        {
            return new SpeechFormat { Tag=1, Channels=1, SampleRate=16000, BytesPerSecond=32000, Align=2, Bits=16 };
        }

        public static void Header(FileStream file)
        {
            uint size = checked((uint)Math.Max(file.Length - 44L, 0L));
            file.Position=0;
            using (var bw=new BinaryWriter(file, System.Text.Encoding.ASCII, true))
            {
                bw.Write(0x46464952); bw.Write(checked(size+36U)); bw.Write(0x45564157);
                bw.Write(0x20746D66); bw.Write(16); bw.Write((ushort)1); bw.Write((ushort)1);
                bw.Write(16000); bw.Write(32000); bw.Write((ushort)2); bw.Write((ushort)16);
                bw.Write(0x61746164); bw.Write(size);
            }
            file.Position=file.Length;
        }
    }

    internal sealed class Mic : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Header
        {
            public IntPtr Data;
            public int Capacity, Recorded;
            public IntPtr User;
            public int Flags, Loops;
            public IntPtr Next, Reserved;
        }

        [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, uint id, ref SpeechFormat fmt, IntPtr callback, IntPtr instance, int flags);
        [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);

        const int BufferSize=4096;
        readonly List<IntPtr> headers=new List<IntPtr>();
        readonly int headerSize=Marshal.SizeOf(typeof(Header));
        readonly byte[] buffer=new byte[BufferSize];
        IntPtr handle;
        FileStream file;
        Thread worker;
        volatile bool stopping;
        int current;
        Exception failure;

        static void Check(int status)
        {
            if(status!=0) throw new InvalidOperationException("无法录音，请检查麦克风连接、设备占用情况和 Windows 麦克风权限（"+status+"）。");
        }

        public void Start(string wavPath)
        {
            if(handle!=IntPtr.Zero) throw new InvalidOperationException("正在录音。");
            failure=null; stopping=false; current=0;
            SpeechFormat fmt=SpeechFormat.Mono16();
            IntPtr h;
            Check(waveInOpen(out h, uint.MaxValue, ref fmt, IntPtr.Zero, IntPtr.Zero, 0));
            handle=h;
            try
            {
                file=new FileStream(wavPath,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
                SpeechFormat.Header(file);
                for(int i=0;i<12;i++)
                {
                    IntPtr p=Marshal.AllocHGlobal(headerSize+BufferSize);
                    headers.Add(p);
                    Header hd=new Header { Data=IntPtr.Add(p,headerSize), Capacity=BufferSize };
                    Marshal.StructureToPtr(hd,p,false);
                    Check(waveInPrepareHeader(handle,p,headerSize));
                    Check(waveInAddBuffer(handle,p,headerSize));
                }
                Check(waveInStart(handle));
                worker=new Thread(Record) { IsBackground=true };
                worker.Start();
            }
            catch { Dispose(); throw; }
        }

        void Drain(bool requeue)
        {
            for(int i=0;i<headers.Count;i++)
            {
                IntPtr p=headers[current];
                Header h=(Header)Marshal.PtrToStructure(p,typeof(Header));
                if((h.Flags&1)==0) break; // WHDR_DONE
                if(h.Recorded>0)
                {
                    if(h.Recorded>BufferSize) throw new IOException("麦克风返回的音频长度异常。");
                    Marshal.Copy(h.Data,buffer,0,h.Recorded);
                    file.Write(buffer,0,h.Recorded);
                }
                current=(current+1)%headers.Count;
                if(requeue) Check(waveInAddBuffer(handle,p,headerSize));
            }
        }

        void Record()
        {
            try
            {
                while(!stopping) { Drain(true); Thread.Sleep(25); }
            }
            catch(Exception e) { failure=e; }
        }

        public void Stop()
        {
            if(handle==IntPtr.Zero) return;
            stopping=true;
            if(worker!=null && worker.IsAlive) worker.Join();
            worker=null;
            try
            {
                Check(waveInReset(handle));
                if(failure!=null) throw new IOException("录音中断，请检查磁盘空间。",failure);
                if(file!=null && headers.Count!=0) Drain(false);
            }
            finally
            {
                foreach(IntPtr p in headers)
                {
                    if(waveInUnprepareHeader(handle,p,headerSize)!=33) Marshal.FreeHGlobal(p);
                }
                headers.Clear();
                waveInClose(handle);
                handle=IntPtr.Zero;
                if(file!=null)
                {
                    try { SpeechFormat.Header(file); }
                    finally { file.Dispose(); file=null; }
                }
            }
        }

        public void Dispose() { try { Stop(); } catch { } }
    }

    internal static class Audio
    {
        const int FirstAudio=unchecked((int)0xfffffffd), AllStreams=unchecked((int)0xfffffffe);
        [DllImport("mfplat.dll")] static extern int MFStartup(int version,int flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IMediaType media);
        [DllImport("mfplat.dll")] static extern int MFInitMediaTypeFromWaveFormatEx(IMediaType media,ref SpeechFormat fmt,int size);
        [DllImport("mfreadwrite.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int MFCreateSourceReaderFromURL(string url,IntPtr attributes,out IReader reader);

        [ComImport, Guid("44AE0FA8-EA31-4109-8D2E-4CAE4997C555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMediaType { }

        [ComImport, Guid("70AE66F2-C809-4E4F-8915-BDCB406B7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IReader
        {
            void GetStreamSelection();
            void SetStreamSelection(int index,[MarshalAs(UnmanagedType.Bool)] bool selected);
            void GetNativeMediaType();
            void GetCurrentMediaType();
            void SetCurrentMediaType(int index,IntPtr reserved,IMediaType media);
            void SetCurrentPosition();
            void ReadSample(int index,int control,out int actual,out int flags,out long time,out ISample sample);
        }

        [ComImport, Guid("C40A00F2-B93A-4D80-AE8C-5A1C634F58E4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISample
        {
            // Reserve the 30 methods inherited from IMFAttributes.
            void GetItem(); void GetItemType(); void CompareItem(); void Compare();
            void GetUINT32(); void GetUINT64(); void GetDouble(); void GetGuid();
            void GetStringLength(); void GetString(); void GetAllocatedString();
            void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown();
            void SetItem(); void DeleteItem(); void DeleteAllItems(); void SetUINT32();
            void SetUINT64(); void SetDouble(); void SetGuid(); void SetString();
            void SetBlob(); void SetUnknown(); void LockStore(); void UnlockStore();
            void GetCount(); void GetItemByIndex(); void CopyAllItems();
            void GetSampleFlags(); void SetSampleFlags(); void GetSampleTime();
            void SetSampleTime(); void GetSampleDuration(); void SetSampleDuration();
            void GetBufferCount(); void GetBufferByIndex();
            void ConvertToContiguousBuffer(out IMediaBuffer data);
        }

        [ComImport, Guid("045FA593-8799-42B8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMediaBuffer
        {
            void Lock(out IntPtr pointer,out int max,out int length);
            void Unlock();
        }

        // Prefer a nearby quiet point when splitting, with no omitted or repeated samples.
        static int SplitAt(byte[] data)
        {
            long minEnergy=long.MaxValue;
            int split=data.Length;
            for(int end=data.Length;end>data.Length-4*32000;end-=3200)
            {
                long energy=0;
                for(int j=end-3200;j<end;j+=2)
                {
                    int val=(short)(data[j]|(data[j+1]<<8));
                    energy+=(long)val*val;
                }
                if(energy<minEnergy) { minEnergy=energy; split=end-1600; }
            }
            return split;
        }

        static void Flush(List<string> files,string dir,byte[] data,int count)
        {
            string name=Path.Combine(dir, "voice-"+Guid.NewGuid().ToString("N")+".wav");
            using(var file=new FileStream(name,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                file.Position=44;
                file.Write(data,0,count);
                SpeechFormat.Header(file);
            }
            files.Add(name);
        }

        static void Decode(string path,string dir,List<string> files,CancellationToken ct)
        {
            IMediaType fmt=null;
            IReader reader=null;
            Marshal.ThrowExceptionForHR(MFStartup(0x20070,1));
            try
            {
                Marshal.ThrowExceptionForHR(MFCreateSourceReaderFromURL(path,IntPtr.Zero,out reader));
                reader.SetStreamSelection(AllStreams,false);
                reader.SetStreamSelection(FirstAudio,true);
                Marshal.ThrowExceptionForHR(MFCreateMediaType(out fmt));
                SpeechFormat format=SpeechFormat.Mono16();
                Marshal.ThrowExceptionForHR(MFInitMediaTypeFromWaveFormatEx(fmt,ref format,Marshal.SizeOf(typeof(SpeechFormat))));
                reader.SetCurrentMediaType(FirstAudio,IntPtr.Zero,fmt);
                int count=0;
                var data=new byte[32000*110];
                while(true)
                {
                    ct.ThrowIfCancellationRequested();
                    int stream, flags;
                    long time;
                    ISample sample;
                    reader.ReadSample(FirstAudio,0,out stream,out flags,out time,out sample);
                    try
                    {
                        if((flags&1)!=0) throw new InvalidDataException("无法读取音轨，请先另存为 WAV 或 MP3。");
                        if(sample!=null)
                        {
                            IMediaBuffer block;
                            sample.ConvertToContiguousBuffer(out block);
                            try
                            {
                                IntPtr pointer; int max,length;
                                block.Lock(out pointer,out max,out length);
                                try
                                {
                                    for(int p=0;p<length;)
                                    {
                                        if(count==data.Length)
                                        {
                                            int n=SplitAt(data);
                                            Flush(files,dir,data,n);
                                            count-=n;
                                            Buffer.BlockCopy(data,n,data,0,count);
                                        }
                                        int part=Math.Min(data.Length-count,length-p);
                                        Marshal.Copy(IntPtr.Add(pointer,p),data,count,part);
                                        count+=part;
                                        p+=part;
                                    }
                                }
                                finally { block.Unlock(); }
                            }
                            finally { Marshal.ReleaseComObject(block); }
                        }
                    }
                    finally { if(sample!=null) Marshal.ReleaseComObject(sample); }
                    if((flags&2)!=0) break;
                }
                if(count>0) Flush(files,dir,data,count);
            }
            finally
            {
                if(reader!=null) Marshal.ReleaseComObject(reader);
                if(fmt!=null) Marshal.ReleaseComObject(fmt);
                MFShutdown();
            }
        }

        public static IEnumerable<string> Parts(string input,string tempDir,CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var file=new FileInfo(input);
            if(!file.Exists || file.Length<=44) throw new InvalidDataException("录音为空或文件不存在，请重新选择。");
            Directory.CreateDirectory(tempDir);
            var files=new List<string>();
            try { Decode(file.FullName,tempDir,files,ct); }
            catch(Exception e)
            {
                if(!(e is COMException || e is DllNotFoundException || e is EntryPointNotFoundException)) throw;
                throw new InvalidDataException("Windows 无法解码此录音。请确认文件含有音轨并转换为 WAV、MP3 或 M4A。",e);
            }
            if(files.Count==0) throw new InvalidDataException("文件中没有可转写的音频。");
            return files;
        }
    }
}

