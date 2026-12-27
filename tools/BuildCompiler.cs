using System;
using System.Linq;
using System.Text;
using System.IO;
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

// The build runs inside PowerShell 7. No PDB, absolute syntax-tree names,
// user metadata, source link, network access or assembly execution.
public static class BuildCompiler {
 public static byte[] Recover(string exe,string asset,int length) {
  using var input=File.OpenRead(exe);
  using var pe=new PEReader(input);
  var metadata=pe.GetMetadataReader();
  var section=pe.GetSectionData(pe.PEHeaders.CorHeader.ResourcesDirectory.RelativeVirtualAddress);
  foreach(var item in metadata.ManifestResources){
   var r=metadata.GetManifestResource(item);
   if(!r.Implementation.IsNil||metadata.GetString(r.Name)!="Redstone.Files."+asset)continue;
   var blob=section.GetReader();
   blob.Offset=checked((int)r.Offset);
   int size=blob.ReadInt32();
   if(size<=0||size>length+65536)throw new InvalidDataException();
   using var stream=new MemoryStream(blob.ReadBytes(size),false);
   using var gzip=new GZipStream(stream,CompressionMode.Decompress);
   var data=new byte[length];gzip.ReadExactly(data);
   if(gzip.ReadByte()!=-1)throw new InvalidDataException();
   return data;
  }
  throw new InvalidDataException("Missing embedded asset: "+asset);
 }
 public static void Compile(string root,string output,string temp,string[] names,string[] paths,string[] refs) {
  var parse=new CSharpParseOptions(LanguageVersion.CSharp7_3);
  var code=Directory.EnumerateFiles(Path.Combine(root,"src"),"*.cs")
    .OrderBy(f=>Path.GetFileName(f),StringComparer.Ordinal)
    .Select(f=>CSharpSyntaxTree.ParseText(File.ReadAllText(f,Encoding.UTF8),parse,"src/"+Path.GetFileName(f),Encoding.UTF8)).ToList();
  code.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(temp,"Assets.g.cs"),Encoding.UTF8),
                                     parse,"Assets.g.cs",Encoding.UTF8));
  var options=new CSharpCompilationOptions(OutputKind.WindowsApplication,
    optimizationLevel:OptimizationLevel.Release,platform:Platform.X64,mainTypeName:"Redstone.AppEntry",
    deterministic:true,concurrentBuild:false);
  var app=CSharpCompilation.Create("RedstoneLink",code,refs.Select(p=>MetadataReference.CreateFromFile(p)),options);
  var resources=names.Zip(paths,(name,file)=>new ResourceDescription("Redstone.Files."+name,()=>File.OpenRead(file),true)).ToList();
  using var manifest=File.OpenRead(Path.Combine(root,"src","app.manifest"));
  using var icon=File.OpenRead(Path.Combine(temp,"icon.ico"));
  using var native=app.CreateDefaultWin32Resources(true,false,manifest,icon);
  using var bin=File.Create(output);
  var result=app.Emit(bin,manifestResources:resources,win32Resources:native);
  foreach(var d in result.Diagnostics.Where(x=>x.Severity>=DiagnosticSeverity.Warning))
   Console.WriteLine(d.ToString());
  if(!result.Success)throw new InvalidOperationException("Build failed.");
 }
}
