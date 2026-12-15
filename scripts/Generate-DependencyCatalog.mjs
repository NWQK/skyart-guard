import {readFile,writeFile} from 'node:fs/promises';
const root=new URL('../',import.meta.url), components=new Map();
for(const project of ['Core','Infrastructure','Service']){
 const d=JSON.parse(await readFile(new URL(`src/SkyartGuard.${project}/packages.lock.json`,root),'utf8'));
 for(const [name,p] of Object.entries(d.dependencies['net11.0']??{})){
  if(p.type==='Project')continue;
  const key=`NuGet:${name}:${p.resolved}`;const old=components.get(key);
  components.set(key,{ecosystem:'NuGet',name,version:p.resolved,direct:p.type==='Direct'||!!old?.direct,buildOnly:false});
 }
}
const lock=JSON.parse(await readFile(new URL('web/package-lock.json',root),'utf8'));
const direct={...lock.packages[''].dependencies,...lock.packages[''].devDependencies};
for(const [key,p] of Object.entries(lock.packages)){
 if(!key.includes('node_modules/')||!p.version)continue;
 const name=key.slice(key.lastIndexOf('node_modules/')+13);
 components.set(`npm:${name}:${p.version}`,{ecosystem:'npm',name,version:p.version,direct:Object.hasOwn(direct,name),buildOnly:!!p.dev});
}
const result=[...components.values()].sort((a,b)=>`${a.ecosystem}:${a.name}`.localeCompare(`${b.ecosystem}:${b.name}`));
await writeFile(new URL('src/SkyartGuard.Infrastructure/dependency-catalog.json',root),JSON.stringify(result,null,2)+'\n');
console.log(`Dependency catalog generated: ${result.length} components`);
