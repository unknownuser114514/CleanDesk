using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

public partial class Scan {
 // Use names and the directory bit only. Safety checks still query live attributes
 // and exclusive handles. Retry a failed listing using the framework reader.
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct FindData {
  internal FileAttributes Attributes;
  internal System.Runtime.InteropServices.ComTypes.FILETIME Created,Accessed,Written;
  internal uint SizeHigh,SizeLow,Reserved0,Reserved1;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] internal string Name;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=14)] internal string ShortName;
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
 static extern IntPtr FindFirstFileExW(string pattern,int level,out FindData data,int search,IntPtr filter,uint flags);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
 static extern bool FindNextFileW(IntPtr handle,out FindData data);
 [DllImport("kernel32.dll",ExactSpelling=true)]
 static extern bool FindClose(IntPtr handle);
 static readonly bool nativeLayout=Marshal.SizeOf(typeof(FindData))==592;
 internal int NativeFolders,ManagedFolders;
 bool TryNames(string path,List<string> names,List<string> dirs){
  if(!nativeLayout||path.Length>=248||!LocalFixed(path)||path.IndexOf('/')>=0)return false;
  string prefix=path.EndsWith("\\",StringComparison.Ordinal)?path:path+"\\";
  FindData data;
  var h=FindFirstFileExW(prefix+"*",1,out data,0,IntPtr.Zero,0);
  if(h==new IntPtr(-1))return false;
  try{
   do{
    if(Cancel)return false;
    string name=data.Name;
    if(name=="."||name=="..")continue;
    if(String.IsNullOrEmpty(name)||prefix.Length+name.Length>=260||
      name.EndsWith(".",StringComparison.Ordinal)||name.EndsWith(" ",StringComparison.Ordinal))return false;
    ((data.Attributes&FileAttributes.Directory)!=0?dirs:names).Add(prefix+name);
   }while(FindNextFileW(h,out data));
   return Marshal.GetLastWin32Error()==18; // ERROR_NO_MORE_FILES
  }finally{FindClose(h);}
 }
 internal void ReadNames(string path,List<string> names,List<string> dirs,bool managedOnly){
  names.Clear();dirs.Clear();
  if(!managedOnly&&TryNames(path,names,dirs)){NativeFolders++;return;}
  names.Clear();dirs.Clear();
  if(Cancel)return;
  ManagedFolders++;
  foreach(var entry in new DirectoryInfo(path).EnumerateFileSystemInfos()){
   if(Cancel)return;
   (entry is DirectoryInfo?dirs:names).Add(entry.FullName);
  }
 }
}
