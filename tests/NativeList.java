package helper;
import java.lang.reflect.Method;
import java.util.*;
/** Exercise the LAN listener from each locally installed vanilla client JAR. */
public final class NativeList {
 public static void main(String[] args)throws Exception{
  Class<?> cls=Class.forName(args[0]);
  var ctor=cls.getConstructors()[0];Class<?> holder=ctor.getParameterTypes()[0];
  Object lists=holder.getConstructor().newInstance();
  Thread listener=(Thread)ctor.newInstance(lists);
  Method dirty=Arrays.stream(holder.getDeclaredMethods()).filter(m->m.getReturnType()==List.class&&m.getParameterCount()==0).findFirst().orElseThrow();
  var need=new HashSet<>(Arrays.asList(args).subList(1,args.length));
  try{
   listener.start();
   long end=System.nanoTime()+10_000_000_000L;
   while(!need.isEmpty()&&System.nanoTime()<end){
    Thread.sleep(110);
    var entries=(List<?>)dirty.invoke(lists);
    if(entries==null)continue;
    for(Object item:entries){
     List<String> data=new ArrayList<>();
     for(Method f:item.getClass().getDeclaredMethods())
      if(f.getReturnType()==String.class&&f.getParameterCount()==0&&java.lang.reflect.Modifier.isPublic(f.getModifiers()))data.add((String)f.invoke(item));
     if(data.stream().anyMatch(t->t.startsWith("好友 · ")))need.removeAll(data);
    }
   }
   if(!need.isEmpty())throw new AssertionError("Expected addresses missing");
   System.out.println("PASS vanilla discovery "+(args.length-1)+" worlds");
  }finally{listener.interrupt();}
 }
}
