using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Weeknote {
    public class Activity {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Category { get; set; }
        public string Start { get; set; }
        public string End { get; set; }
        public string Notes { get; set; }
        [ScriptIgnore] public DateTime From { get { return Dates.Parse(Start); } }
        [ScriptIgnore] public DateTime To { get { return Dates.Parse(End); } }
    }
    public class Deadline {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Due { get; set; }
        public bool AllDay { get; set; }
        public bool Done { get; set; }
        public string Notes { get; set; }
        [ScriptIgnore] public DateTime When { get { return Dates.Parse(Due); } }
        [ScriptIgnore] public DateTime Cutoff { get { return AllDay ? When.Date.AddDays(1) : When; } }
    }
    public class Settings {
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public bool Pinned { get; set; }
        public int Step { get; set; }
        public string View { get; set; }
        public Settings() { Width=790; Height=740; Left=-99999; Top=-99999; Pinned=true; Step=30; View="日"; }
    }
    public class State {
        public int Version { get; set; }
        public List<Activity> Activities { get; set; }
        public List<Deadline> Deadlines { get; set; }
        public Settings Settings { get; set; }
        public State() { Version=1; Activities=new List<Activity>(); Deadlines=new List<Deadline>(); Settings=new Settings(); }
    }
    public static class Dates {
        public static DateTime Parse(string s) { return DateTime.ParseExact(s,"yyyy-MM-dd'T'HH:mm:ss",CultureInfo.InvariantCulture); }
        public static string Stamp(DateTime d) { return d.ToString("yyyy-MM-dd'T'HH:mm:ss",CultureInfo.InvariantCulture); }
        public static DateTime Monday(DateTime d) { return d.Date.AddDays(-(((int)d.DayOfWeek+6)%7)); }
        public static double Minutes(Activity a,DateTime start,DateTime end) {
            DateTime l=a.From>start?a.From:start, r=a.To<end?a.To:end;
            return Math.Max(0,(r-l).TotalMinutes);
        }
        public static string Hours(double minutes) { return (minutes/60).ToString("0.##",CultureInfo.InvariantCulture)+" h"; }
    }
    public class Store {
        public static readonly string[] Categories={"工作","睡觉","娱乐","生活","科研","学习/上课","其他"};
        public State Data { get; private set; }
        public string FilePath { get; private set; }
        public bool Recovered { get; private set; }
        public static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength=32*1024*1024, RecursionLimit=100 }; }
        public Store(string path) {
            FilePath=path;
            if(!File.Exists(path)) { Data=new State(); return; }
            try { Data=Read(path); }
            catch(Exception first) {
                try {
                    Data=Read(path+".bak"); Recovered=true;
                    File.Copy(path,path+".damaged-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),false);
                    File.Copy(path+".bak",path,true);
                } catch { throw new IOException("数据文件及自动备份无法读取。为保护记录，程序没有覆盖原文件。\n位置："+path,first); }
            }
        }
        public static State Read(string path) { State s=Json().Deserialize<State>(File.ReadAllText(path,Encoding.UTF8)); Validate(s); return s; }
        public static State Copy(State s) { return Json().Deserialize<State>(Json().Serialize(s)); }
        public static void Validate(State s) {
            if(s==null||s.Version!=1||s.Activities==null||s.Deadlines==null||s.Settings==null) throw new ArgumentException("不支持的数据格式。");
            var ids=new HashSet<string>();
            foreach(Activity a in s.Activities.OrderBy(x=>x.Start)) {
                if(a==null||String.IsNullOrWhiteSpace(a.Id)||!ids.Add(a.Id)||String.IsNullOrWhiteSpace(a.Title)||!Categories.Contains(a.Category)) throw new ArgumentException("时间记录格式不正确。");
                if(a.From.Year<1900||a.To.Year>2200||a.To<=a.From||(a.To-a.From).TotalDays>7) throw new ArgumentException("结束时间应晚于开始时间，单条记录最长为 7 天，日期范围为 1900—2200 年。");
            }
            var ordered=s.Activities.OrderBy(x=>x.From).ToList();
            for(int i=1;i<ordered.Count;i++) if(ordered[i].From<ordered[i-1].To) throw new ArgumentException("这段时间已有记录，请修改时间或先编辑原记录，避免重复统计。");
            foreach(Deadline d in s.Deadlines) {
                if(d==null||String.IsNullOrWhiteSpace(d.Id)||!ids.Add(d.Id)||String.IsNullOrWhiteSpace(d.Title)) throw new ArgumentException("DDL 格式不正确。");
                DateTime when=d.When; if(when.Year<1900||when.Year>2200) throw new ArgumentException("DDL 日期应在 1900—2200 年。");
            }
            if(s.Settings.Step!=15&&s.Settings.Step!=30&&s.Settings.Step!=60) s.Settings.Step=30;
            if(!new[]{"日","周","月","年"}.Contains(s.Settings.View)) s.Settings.View="周";
            if(Double.IsNaN(s.Settings.Width)||Double.IsInfinity(s.Settings.Width)||s.Settings.Width<620) s.Settings.Width=790;
            if(Double.IsNaN(s.Settings.Height)||Double.IsInfinity(s.Settings.Height)||s.Settings.Height<480) s.Settings.Height=740;
            if(Double.IsNaN(s.Settings.Left)||Double.IsInfinity(s.Settings.Left)) s.Settings.Left=-99999;
            if(Double.IsNaN(s.Settings.Top)||Double.IsInfinity(s.Settings.Top)) s.Settings.Top=-99999;
        }
        public void Commit(Action<State> update) {
            State next=Copy(Data); update(next); Validate(next);
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            string temp=FilePath+".tmp";
            File.WriteAllText(temp,Json().Serialize(next),new UTF8Encoding(false));
            if(File.Exists(FilePath)) File.Replace(temp,FilePath,FilePath+".bak"); else File.Move(temp,FilePath);
            Data=next;
        }
        public Dictionary<string,double> Totals(DateTime start,DateTime end) {
            return Categories.ToDictionary(c=>c,c=>Data.Activities.Where(a=>a.Category==c).Sum(a=>Dates.Minutes(a,start,end)));
        }
        public void Merge(State incoming) {
            Validate(incoming);
            Commit(s=> {
                foreach(var a in incoming.Activities) if(!s.Activities.Any(x=>x.Id==a.Id)) s.Activities.Add(a);
                foreach(var d in incoming.Deadlines) if(!s.Deadlines.Any(x=>x.Id==d.Id)) s.Deadlines.Add(d);
            });
        }
    }
}
