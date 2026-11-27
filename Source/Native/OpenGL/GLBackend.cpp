
#include "Precomp.h"
#include "GLBackend.h"
#include "GLRenderDevice.h"
#include "GLVertexBuffer.h"
#include "GLIndexBuffer.h"
#include "GLTexture.h"

RenderDevice* GLBackend::NewRenderDevice(void* disp, void* window, bool debug)
{
	GLRenderDevice* device = new GLRenderDevice(disp, window, debug);
	if (!device->Context)
	{
		delete device;
		return nullptr;
	}
	else
	{
		return device;
	}
}

void GLBackend::DeleteRenderDevice(RenderDevice* device)
{
	delete device;
}

VertexBuffer* GLBackend::NewVertexBuffer()
{
	return new GLVertexBuffer();
}

void GLBackend::DeleteVertexBuffer(VertexBuffer* buffer)
{
	GLRenderDevice::DeleteObject(static_cast<GLVertexBuffer*>(buffer));
}

IndexBuffer* GLBackend::NewIndexBuffer()
{
	return new GLIndexBuffer();
}

void GLBackend::DeleteIndexBuffer(IndexBuffer* buffer)
{
	GLRenderDevice::DeleteObject(static_cast<GLIndexBuffer*>(buffer));
}

Texture* GLBackend::NewTexture()
{
	return new GLTexture();
}

void GLBackend::DeleteTexture(Texture* texture)
{
	GLRenderDevice::DeleteObject(static_cast<GLTexture*>(texture));
}
