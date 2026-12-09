import * as THREE from 'https://cdn.jsdelivr.net/npm/three@0.160.0/build/three.module.js';
import { OrbitControls } from 'https://cdn.jsdelivr.net/npm/three@0.160.0/examples/jsm/controls/OrbitControls.js';
import { OBJLoader } from 'https://cdn.jsdelivr.net/npm/three@0.160.0/examples/jsm/loaders/OBJLoader.js';
import { MTLLoader } from 'https://cdn.jsdelivr.net/npm/three@0.160.0/examples/jsm/loaders/MTLLoader.js';
import { RoomEnvironment } from 'https://cdn.jsdelivr.net/npm/three@0.160.0/examples/jsm/environments/RoomEnvironment.js';

const canvas=document.getElementById('view');
const renderer=new THREE.WebGLRenderer({canvas,antialias:true,alpha:false});
renderer.setPixelRatio(Math.min(devicePixelRatio,2));
renderer.setSize(canvas.clientWidth,canvas.clientHeight,false);
renderer.outputColorSpace=THREE.SRGBColorSpace;
renderer.toneMapping=THREE.ACESFilmicToneMapping;
renderer.toneMappingExposure=1.1;

const scene=new THREE.Scene();
scene.background=new THREE.Color(0x101216);
const environmentGenerator=new THREE.PMREMGenerator(renderer);
const studioEnvironment=new RoomEnvironment();
scene.environment=environmentGenerator.fromScene(studioEnvironment,0.04).texture;
environmentGenerator.dispose();
let environmentIntensity=1.35;
const camera=new THREE.PerspectiveCamera(42,1,0.01,10000);
camera.position.set(3,2.2,3.8);
const controls=new OrbitControls(camera,renderer.domElement);
controls.enableDamping=true;
controls.target.set(0,0.5,0);
scene.add(new THREE.HemisphereLight(0xc9dcff,0x35313a,1.35));
const key=new THREE.DirectionalLight(0xffffff,3.2);key.position.set(4,6,5);scene.add(key);
const fill=new THREE.DirectionalLight(0x9dbbff,1.2);fill.position.set(-5,2,-3);scene.add(fill);
const rim=new THREE.DirectionalLight(0xffffff,2);rim.position.set(1,4,-5);scene.add(rim);
const grid=new THREE.GridHelper(10,20,0x38414d,0x252b33);grid.position.y=-0.001;scene.add(grid);

let model=null;
let materialsByName=new Map(); // material name -> every matching Three.js material instance
let whiteMaterialsByName=new Map();
let focusedMaterialName=null;
let requestedShowAll=false;
let requestedMaterialName=null;
let materialSetsByMesh=new WeakMap();
let loadSerial=0;
const resize=()=>{const w=canvas.clientWidth,h=canvas.clientHeight;camera.aspect=w/Math.max(h,1);camera.updateProjectionMatrix();renderer.setSize(w,h,false);};
new ResizeObserver(resize).observe(canvas);
function animate(){requestAnimationFrame(animate);controls.update();renderer.render(scene,camera);}animate();

function frameObject(object){
 const box=new THREE.Box3().setFromObject(object);
 if(box.isEmpty())return false;
 const size=box.getSize(new THREE.Vector3()),center=box.getCenter(new THREE.Vector3());
 const max=Math.max(size.x,size.y,size.z)||1;
 object.position.sub(center);
 camera.near=max/1000;camera.far=max*100;
 camera.position.set(max*1.6,max*1.05,max*1.8);
 camera.updateProjectionMatrix();
 controls.target.set(0,0,0);controls.minDistance=max*.15;controls.maxDistance=max*12;
 grid.scale.setScalar(Math.max(1,max/5));grid.position.y=-size.y/2;
 controls.update();
 return true;
}
function showStatus(message){document.getElementById('hint').textContent=message;}
function materialKey(name){return String(name??'').trim().toLocaleLowerCase();}

function toEditableMaterial(source){
 if(source.isMeshStandardMaterial||source.isMeshPhysicalMaterial)return source;
 const ns=Number.isFinite(source.shininess)?source.shininess:32;
 const roughness=Math.max(0.04,Math.min(1,Math.sqrt(2/(ns+2))));
 return new THREE.MeshPhysicalMaterial({name:source.name,color:source.color?.clone()||new THREE.Color(0xffffff),map:source.map||null,alphaMap:source.alphaMap||null,aoMap:source.aoMap||null,emissive:source.emissive?.clone()||new THREE.Color(0),emissiveMap:source.emissiveMap||null,normalMap:source.normalMap||null,normalScale:source.normalScale?.clone(),bumpMap:source.bumpMap||null,bumpScale:source.bumpScale,displacementMap:source.displacementMap||null,displacementScale:source.displacementScale,specularColor:source.specular?.clone()||new THREE.Color(0x111111),specularIntensity:1,roughness,metalness:0,transparent:source.transparent,opacity:source.opacity,side:source.side,vertexColors:source.vertexColors,wireframe:source.wireframe,flatShading:source.flatShading,depthWrite:source.depthWrite,depthTest:source.depthTest});
}

window.loadObjData=function(data,initialMaterials=[],showAll=false,selectedName=null){
 const serial=++loadSerial;
 showStatus('Parsing model and materials…');
 try{
  let materialCreator=null;
  const hasMtl=!!data.mtlText;
  if(hasMtl){
   try{
    const loader=new MTLLoader();
    materialCreator=loader.parse(data.mtlText,data.textureBaseUrl||'');
    materialCreator.preload();
   }catch(e){console.error('MTL parse failed:',e);showStatus('MTL could not be parsed – displaying OBJ with fallback materials…');}
  }
  if(serial!==loadSerial)return;
  const loader=new OBJLoader();
  if(materialCreator)loader.setMaterials(materialCreator);
  const object=loader.parse(data.objText);
  if(model)scene.remove(model);
  model=object;scene.add(model);
  materialsByName.clear();
  whiteMaterialsByName.clear();
  materialSetsByMesh=new WeakMap();
  focusedMaterialName=null;
  model.traverse(node=>{
   if(!node.isMesh)return;
   const mats=Array.isArray(node.material)?node.material:[node.material];
   const originals=mats.map(sourceMat=>sourceMat?toEditableMaterial(sourceMat):sourceMat);
   originals.forEach(mat=>{if(mat)mat.envMapIntensity=environmentIntensity;});
   const whites=originals.map(mat=>{
    if(!mat)return mat;
    const key=materialKey(mat.name);
    if(!materialsByName.has(key))materialsByName.set(key,new Set());
    materialsByName.get(key).add(mat);
    const white=mat.clone();
    white.color?.setRGB(1,1,1);
    white.map=null; white.normalMap=null; white.bumpMap=null;
    white.roughness=0.85; white.metalness=0; white.envMapIntensity=environmentIntensity; white.emissive?.setRGB(0,0,0);
    return white;
   });
   materialSetsByMesh.set(node,{originals,whites,isArray:Array.isArray(node.material)});
   node.material=Array.isArray(node.material)?originals:originals[0];
  });
  if(!frameObject(model))throw new Error('The OBJ contains no visible geometry.');
  for(const materialData of initialMaterials) window.updateMaterial(materialData);
  applyMaterialView(showAll,selectedName);
  showStatus(hasMtl?'Model and MTL loaded · Drag to orbit · Scroll to zoom':'Model loaded (no MTL found) · Drag to orbit · Scroll to zoom');
 }catch(e){
  console.error(e);
  showStatus('Could not display model: '+(e?.message||e));
 }
};
function applyMaterialView(showAll,name){
 requestedShowAll=!!showAll;
 requestedMaterialName=name||null;
 focusedMaterialName=requestedShowAll?null:requestedMaterialName;
 if(!model)return;
 model.traverse(node=>{
  if(!node.isMesh)return;
  const set=materialSetsByMesh.get(node);
  if(!set)return;
  const selectedKey=materialKey(name);
  const shown=showAll?set.originals:set.originals.map((mat,i)=>!mat?mat:(String(mat.name??'').trim().toLocaleLowerCase()===selectedKey?mat:set.whites[i]));
  node.material=set.isArray?shown:shown[0];
 });
}
window.setMaterialView=function(showAll,name){applyMaterialView(!!showAll,name||null);};
window.focusMaterial=function(name){applyMaterialView(false,name);};
window.viewAllMaterials=function(){applyMaterialView(true,null);};
window.setEnvironmentIntensity=function(value){
 environmentIntensity=Math.max(0,Math.min(3,Number(value)||0));
 if(!model)return;
 model.traverse(node=>{
  if(!node.isMesh)return;
  const set=materialSetsByMesh.get(node);
  if(!set)return;
  for(const mat of [...set.originals,...set.whites])if(mat)mat.envMapIntensity=environmentIntensity;
 });
};
window.updateMaterial=function(data){
 if(!model)return;
 const instances=materialsByName.get(materialKey(data.name));
 if(!instances||instances.size===0)return;
 for(const mat of instances){
  if(data.diffuse&&mat.color)mat.color.setRGB(...data.diffuse);
  if(data.specular&&mat.specularColor)mat.specularColor.setRGB(...data.specular);
  if(Number.isFinite(data.roughness))mat.roughness=Math.max(0,Math.min(1,data.roughness));
  if(Number.isFinite(data.metalness))mat.metalness=Math.max(0,Math.min(1,data.metalness));
  if('opacity'in data){mat.opacity=data.opacity;mat.transparent=data.opacity<1;mat.needsUpdate=true;}
 }
};
