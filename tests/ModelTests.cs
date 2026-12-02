using System;
using System.IO;
using System.Linq;
using Weeknote;

public static class ModelTests {
    static int passed;
    static DateTime day=new DateTime(2026,12,2);
    static void Check(bool value,string name) { if(!value) throw new Exception("FAIL: "+name); passed++; Console.WriteLine("PASS: "+name); }
    static void Reject(Action action,string name) { bool rejected=false; try { action(); } catch(ArgumentException) { rejected=true; } Check(rejected,name); }
    static Activity A(string id,DateTime start,DateTime end,string cat="工作") { return new Activity { Id=id,Title="测试记录",Category=cat,Start=Dates.Stamp(start),End=Dates.Stamp(end) }; }
    static Deadline D(string id,DateTime date,bool ad) { return new Deadline { Id=id,Title="提交作业",Due=Dates.Stamp(date),AllDay=ad }; }
    public static int Main() {
        string dir=Path.Combine(Path.GetTempPath(),"weeknote-test-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        try {
            string path=Path.Combine(dir,"data.json"); var store=new Store(path);
            Check(store.Data.Activities.Count==0,"fresh store is empty");
            Check(Dates.Monday(new DateTime(2027,1,3))==new DateTime(2026,12,28),"week starts Monday across year boundary");
            var overnight=A("night",day.AddHours(23),day.AddDays(1).AddHours(7),"睡觉");
            store.Commit(s=>s.Activities.Add(overnight));
            Check(store.Totals(day,day.AddDays(1))["睡觉"]==60,"overnight split: first day 1h");
            Check(store.Totals(day.AddDays(1),day.AddDays(2))["睡觉"]==420,"overnight split: second day 7h");
            Check(store.Totals(day,day.AddDays(7)).Values.Sum()==480,"week counts overnight once");
            Check(store.Totals(day.AddDays(2),day.AddDays(3)).Values.Sum()==0,"outside period counts zero");
            Reject(()=>store.Commit(s=>s.Activities.Add(A("overlap",day.AddDays(1).AddHours(6),day.AddDays(1).AddHours(8)))),"overlap rejected");
            Check(store.Data.Activities.Count==1&&new Store(path).Data.Activities.Count==1,"rejected update leaves memory and disk intact");
            store.Commit(s=>s.Activities.Add(A("adjacent",day.AddDays(1).AddHours(7),day.AddDays(1).AddHours(8))));
            Check(store.Data.Activities.Count==2,"adjacent intervals accepted");
            Reject(()=>store.Commit(s=>s.Activities.Add(A("reverse",day.AddHours(10),day.AddHours(9)))),"negative duration rejected");
            Reject(()=>store.Commit(s=>s.Activities.Add(A("zero",day.AddHours(9),day.AddHours(9)))),"zero duration rejected");
            Reject(()=>store.Commit(s=>s.Activities.Add(A("badcat",day.AddHours(9),day.AddHours(10),"其他"))),"unknown category rejected");
            Reject(()=>store.Commit(s=>s.Activities.Add(A("night",day.AddHours(9),day.AddHours(10)))),"duplicate IDs rejected");
            store.Commit(s=> { s.Deadlines.Add(D("all",day,true)); s.Deadlines.Add(D("timed",day.AddHours(18),false)); });
            var reload=new Store(path);
            Check(reload.Data.Deadlines.Count==2&&reload.Data.Deadlines[0].Title=="提交作业","Chinese text and deadlines persist after restart");
            Check(reload.Data.Deadlines[0].Cutoff==day.AddDays(1),"date-only task expires at next midnight");
            Check(reload.Data.Deadlines[1].Cutoff==day.AddHours(18),"timed task keeps exact deadline");
            Check(!File.ReadAllText(path).Contains("/Date("),"JSON stores ISO local times without computed date fields");
            var incoming=new State(); incoming.Activities.Add(A("merge",day.AddHours(9),day.AddHours(9.5))); incoming.Deadlines.Add(D("new",day.AddDays(2),true)); reload.Merge(incoming); reload.Merge(incoming);
            Check(reload.Data.Activities.Count==3&&reload.Data.Deadlines.Count==3,"merge is idempotent and adds new IDs");
            var conflict=new State(); conflict.Activities.Add(A("conflict",day.AddHours(9.25),day.AddHours(10))); conflict.Deadlines.Add(D("should-not-add",day,true));
            Reject(()=>reload.Merge(conflict),"conflicting import is rejected atomically");
            Check(reload.Data.Deadlines.Count==3,"rejected import does not partially add tasks");
            Check(File.Exists(path+".bak"),"atomic saves produce backup");
            File.WriteAllText(path,"{broken json"); var recovered=new Store(path);
            Check(recovered.Recovered&&recovered.Data.Activities.Count>0,"corrupted primary recovers from backup");
            Check(Directory.GetFiles(dir,"*.damaged-*").Length==1,"corrupted primary preserved separately");
            var leap=A("leap",new DateTime(2028,2,29,23,30,0),new DateTime(2028,3,1,0,30,0));
            Check(Dates.Minutes(leap,new DateTime(2028,2,1),new DateTime(2028,3,1))==30,"leap month boundary clips precisely");
            Console.WriteLine("All "+passed+" checks passed."); return 0;
        } catch(Exception e) { Console.Error.WriteLine(e); return 1; }
        finally { Directory.Delete(dir,true); }
    }
}
