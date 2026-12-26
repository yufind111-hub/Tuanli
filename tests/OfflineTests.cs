using System;
using System.Threading;
using System.Diagnostics;
using Tuanli;
class OfflineTests {
    static int Main(string[] args){
        var options=new ChatOptions{Speak=false,Mode=ChatMode.Offline};
        string runtime=args.Length>0?args[0]:"ai/runtime";
        // The offline model is a separate download. Skip instead of failing when
        // this machine does not have it, the same way the voice pack is handled.
        if(args.Length==0&&!new OfflineLibrary(runtime).Ready(OfflineLibrary.Original)){
            Console.WriteLine("Offline model absent at "+runtime+". Integration tests skipped.");
            return 0;
        }
        try{
            using(var c=new CancellationTokenSource(95000))
            using(var ai=new BobEngine(runtime)){
                foreach(string prompt in new[]{"你好，你叫什么？","我今天写完了一篇很难的文章，你能夸夸我吗？","我刚写完了什么呀？","下一篇可以写什么？"}){
                    var w=Stopwatch.StartNew();
                    string s=ai.ReplyAsync(options,prompt,c.Token).GetAwaiter().GetResult();
                    if(s.Length==0||s.Contains("<think>"))throw new Exception("Invalid response");
                    if(BobEngine.RecallRequest(prompt)&&!s.Contains("一篇很难的文章"))throw new Exception("Verbatim recall failed");
                    Console.WriteLine("{0}ms {1} > {2}",w.ElapsedMilliseconds,prompt,s);
                }
            }
            return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
